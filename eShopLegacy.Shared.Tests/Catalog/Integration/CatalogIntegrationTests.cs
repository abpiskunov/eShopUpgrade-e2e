#if NET10_0_OR_GREATER
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests.Catalog.Integration;

[TestClass]
public sealed class CatalogIntegrationTestEnvironment
{
    private const string SqlServerPassword = "yourStrong(!)Password1";
    internal static MsSqlTestcontainer? SqlServerContainer { get; private set; }

    [AssemblyInitialize]
    public static async Task Initialize(TestContext context)
    {
        var configuration = new MsSqlTestcontainerConfiguration
        {
            Password = SqlServerPassword
        };

        SqlServerContainer = new TestcontainersBuilder<MsSqlTestcontainer>()
            .WithDatabase(configuration)
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithCleanUp(true)
            .Build();
        await SqlServerContainer.StartAsync().ConfigureAwait(false);
    }

    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        if (SqlServerContainer != null)
        {
            await SqlServerContainer.DisposeAsync().ConfigureAwait(false);
            SqlServerContainer = null;
        }
    }
}

[TestClass]
public sealed class CatalogSchemaDeploymentTests
{
    [TestMethod]
    public async Task Deployment_preserves_populated_catalog_data()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var initializer = CatalogTestHelpers.CreateInitializationService(database.ConnectionString);
        await initializer.InitializeAsync().ConfigureAwait(false);

        var before = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var after = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        CollectionAssert.AreEqual(before.Brands.ToList(), after.Brands.ToList());
        CollectionAssert.AreEqual(before.Types.ToList(), after.Types.ToList());
        CollectionAssert.AreEqual(before.Items.ToList(), after.Items.ToList());
    }
}

[TestClass]
public sealed class CatalogSequenceAllocationTests
{
    [TestMethod]
    public async Task Interleaved_writers_allocate_unique_ids_and_resume_after_restart()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var initializer = CatalogTestHelpers.CreateInitializationService(database.ConnectionString);
        await initializer.InitializeAsync().ConfigureAwait(false);
        await database.ExecuteAsync("DELETE FROM dbo.Catalog;").ConfigureAwait(false);

        var concurrent = Task.WhenAll(
            InsertWithEfCoreAsync(database.ConnectionString, 24, "EFCORE-A"),
            InsertWithLegacyAsync(database.ConnectionString, 24, "LEGACY-A"));
        await concurrent.ConfigureAwait(false);

        await InsertWithEfCoreAsync(database.ConnectionString, 6, "EFCORE-RESTART").ConfigureAwait(false);
        await InsertWithLegacyAsync(database.ConnectionString, 6, "LEGACY-RESTART").ConfigureAwait(false);

        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(60, snapshot.Items.Count, "Unexpected catalog row count after interleaved writers.");
        Assert.AreEqual(60, snapshot.Items.Select(i => i.Id).Distinct().Count(), "Duplicate IDs detected.");
        Assert.IsTrue(snapshot.Items.Any(i => i.Name.StartsWith("EFCORE", StringComparison.Ordinal)));
        Assert.IsTrue(snapshot.Items.Any(i => i.Name.StartsWith("LEGACY", StringComparison.Ordinal)));
        Assert.IsTrue(IsStrictlyAscending(snapshot.Items.Select(i => i.Id)), "IDs must be strictly increasing.");
    }

    [TestMethod]
    public async Task Sequence_allocation_detects_int32_overflow()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var initializer = CatalogTestHelpers.CreateInitializationService(database.ConnectionString);
        await initializer.InitializeAsync().ConfigureAwait(false);
        await database.ExecuteAsync("DELETE FROM dbo.Catalog;").ConfigureAwait(false);
        await database.ExecuteAsync("ALTER SEQUENCE dbo.catalog_hilo RESTART WITH 2147483642;").ConfigureAwait(false);

        var overflow = await Assert.ThrowsExceptionAsync<OverflowException>(
            () => InsertWithEfCoreAsync(database.ConnectionString, 1, "OVERFLOW")).ConfigureAwait(false);
        StringAssert.Contains(overflow.Message, "Sequence allocation exceeded", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task InsertWithEfCoreAsync(string connectionString, int count, string namePrefix)
    {
        var options = CatalogTestHelpers.CreateOptions(connectionString);
        await using var context = new CatalogDbContext(options);

        for (var i = 0; i < count; i++)
        {
            context.CatalogItems.Add(new CatalogItem
            {
                CatalogBrandId = 1,
                CatalogTypeId = 1,
                Description = $"EF Core seed {namePrefix}-{i}",
                Name = $"{namePrefix}-{i}",
                Price = 10 + i,
                PictureFileName = $"{namePrefix}-{i}.png",
                AvailableStock = 5
            });
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    private static async Task InsertWithLegacyAsync(string connectionString, int count, string namePrefix)
    {
        var sequence = new CatalogItemHiLoSequence();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        for (var i = 0; i < count; i++)
        {
            var id = sequence.GetNextValue(() => FetchNextBlock(connection));
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO dbo.Catalog
                (Id, CatalogTypeId, CatalogBrandId, Name, Description, Price, PictureFileName, AvailableStock, RestockThreshold, MaxStockThreshold, OnReorder)
                VALUES (@Id, 1, 1, @Name, @Description, @Price, @Picture, 10, 1, 100, 0);
                """;
            command.Parameters.AddWithValue("@Id", id);
            command.Parameters.AddWithValue("@Name", $"{namePrefix}-{i}");
            command.Parameters.AddWithValue("@Description", $"Legacy seed {namePrefix}-{i}");
            command.Parameters.AddWithValue("@Price", 15 + i);
            command.Parameters.AddWithValue("@Picture", $"{namePrefix}-{i}.png");
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
    }

    private static int FetchNextBlock(SqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NEXT VALUE FOR [dbo].[catalog_hilo]";
        var result = command.ExecuteScalar();
        var value = Convert.ToInt64(result);
        if (value > int.MaxValue)
        {
            throw new OverflowException("Sequence allocation exceeded Int32.MaxValue.");
        }

        return (int)value;
    }

    private static bool IsStrictlyAscending(IEnumerable<int> values)
    {
        var previous = int.MinValue;
        foreach (var value in values)
        {
            if (value <= previous)
            {
                return false;
            }

            previous = value;
        }

        return true;
    }
}

[TestClass]
public sealed class CatalogInitializationServiceIntegrationTests
{
    [TestMethod]
    public async Task Default_initialization_is_idempotent_and_concurrent_safe()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = false });

        await Task.WhenAll(initializer.InitializeAsync(), initializer.InitializeAsync()).ConfigureAwait(false);
        var snapshotAfterFirst = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        await initializer.InitializeAsync().ConfigureAwait(false);
        var snapshotAfterSecond = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        CollectionAssert.AreEqual(snapshotAfterFirst.Items.ToList(), snapshotAfterSecond.Items.ToList());
        CollectionAssert.AreEqual(snapshotAfterFirst.Brands.ToList(), snapshotAfterSecond.Brands.ToList());
        CollectionAssert.AreEqual(snapshotAfterFirst.Types.ToList(), snapshotAfterSecond.Types.ToList());
    }

    [TestMethod]
    public async Task Missing_customization_archive_rolls_back_and_recovers_with_valid_inputs()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var brokenProvider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            archiveBytes: null);
        var validProvider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("png1"))));

        var recordingStorage = new RecordingPictureStorage();
        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = true },
            brokenProvider,
            new BlobCatalogPictureSink(recordingStorage));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => initializer.InitializeAsync()).ConfigureAwait(false);
        var emptySnapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(0, emptySnapshot.Items.Count, "Catalog rows should roll back when customization assets are missing.");

        initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = true },
            validProvider,
            new BlobCatalogPictureSink(recordingStorage));
        await initializer.InitializeAsync().ConfigureAwait(false);

        var populatedSnapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(1, populatedSnapshot.Items.Count);
        Assert.AreEqual("Custom Item", populatedSnapshot.Items[0].Name);
        Assert.IsTrue(recordingStorage.Files.ContainsKey("custom.png"));
    }

    [TestMethod]
    public async Task Failed_picture_upload_rolls_back_until_sink_succeeds()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("first"))));

        var storage = new RecordingPictureStorage(failuresBeforeSuccess: 1);
        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(storage));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => initializer.InitializeAsync()).ConfigureAwait(false);
        var rolledBack = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(0, rolledBack.Items.Count);

        await initializer.InitializeAsync().ConfigureAwait(false);
        var populated = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        CollectionAssert.AreEqual(new[] { "custom.png" }, storage.Files.Keys.ToArray());
        Assert.AreEqual(1, populated.Items.Count);
    }
}

[TestClass]
public sealed class BlobCatalogPictureSinkTests
{
    [TestMethod]
    public async Task Uploads_custom_entries_without_touching_existing_objects()
    {
        var existing = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["existing.png"] = Encoding.UTF8.GetBytes("original")
        };
        var storage = new RecordingPictureStorage(existingObjects: existing);
        var sink = new BlobCatalogPictureSink(storage);

        var archive = TestCatalogSeedFiles.CreateArchive(
            ("first.png", Encoding.UTF8.GetBytes("first-bytes")),
            ("second.png", Encoding.UTF8.GetBytes("second-bytes")));

        using var archiveStream = new MemoryStream(archive, writable: false);
        sink.ReplacePicturesFromArchive(archiveStream);

        using var archiveStream2 = new MemoryStream(
            TestCatalogSeedFiles.CreateArchive(("first.png", Encoding.UTF8.GetBytes("first-update"))),
            writable: false);
        sink.ReplacePicturesFromArchive(archiveStream2);

        Assert.AreEqual(3, storage.Files.Count);
        CollectionAssert.Contains(storage.Files.Keys.ToArray(), "existing.png");
        CollectionAssert.Contains(storage.Files.Keys.ToArray(), "first.png");
        CollectionAssert.Contains(storage.Files.Keys.ToArray(), "second.png");
        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("first-update"), storage.Files["first.png"]);
    }
}

internal static class CatalogTestHelpers
{
    public static DbContextOptions<CatalogDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .Options;

    public static CatalogInitializationService CreateInitializationService(
        string connectionString,
        CatalogSeedOptions? seedOptions = null,
        ICatalogSeedFileProvider? provider = null,
        ICatalogPictureSink? pictureSink = null)
    {
        return new CatalogInitializationService(
            CreateOptions(connectionString),
            seedOptions ?? new CatalogSeedOptions(),
            provider ?? EmbeddedCatalogSeedFileProvider.Instance,
            pictureSink ?? NullCatalogPictureSink.Instance,
            new CatalogItemHiLoSequence(),
            new CatalogInitializationOptions
            {
                CommandTimeout = TimeSpan.FromSeconds(30),
                LockTimeout = TimeSpan.FromSeconds(30)
            });
    }
}

internal sealed record CatalogStateSnapshot(
    IReadOnlyList<CatalogPrincipalSnapshot> Brands,
    IReadOnlyList<CatalogPrincipalSnapshot> Types,
    IReadOnlyList<CatalogItemSnapshot> Items)
{
    public static async Task<CatalogStateSnapshot> CaptureAsync(string connectionString)
    {
        var options = CatalogTestHelpers.CreateOptions(connectionString);
        await using var context = new CatalogDbContext(options);

        var brands = await context.CatalogBrands.AsNoTracking()
            .OrderBy(b => b.Id)
            .Select(b => new CatalogPrincipalSnapshot(b.Id, b.Brand))
            .ToListAsync().ConfigureAwait(false);

        var types = await context.CatalogTypes.AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(t => new CatalogPrincipalSnapshot(t.Id, t.Type))
            .ToListAsync().ConfigureAwait(false);

        var items = await context.CatalogItems.AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new CatalogItemSnapshot(i.Id, i.CatalogBrandId, i.CatalogTypeId, i.Price, i.Name))
            .ToListAsync().ConfigureAwait(false);

        return new CatalogStateSnapshot(brands, types, items);
    }
}

internal sealed record CatalogPrincipalSnapshot(int Id, string Name);

internal sealed record CatalogItemSnapshot(int Id, int BrandId, int TypeId, decimal Price, string Name);

internal sealed class NullCatalogPictureSink : ICatalogPictureSink
{
    public static NullCatalogPictureSink Instance { get; } = new();
    private NullCatalogPictureSink()
    {
    }

    public void ReplacePicturesFromArchive(Stream archiveStream)
    {
    }
}

internal sealed class RecordingPictureStorage : IPictureStorage
{
    private readonly Dictionary<string, byte[]> _files;
    private int _failuresRemaining;

    public RecordingPictureStorage(int failuresBeforeSuccess = 0, IDictionary<string, byte[]>? existingObjects = null)
    {
        _failuresRemaining = failuresBeforeSuccess;
        _files = existingObjects != null
            ? new Dictionary<string, byte[]>(existingObjects, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyDictionary<string, byte[]> Files => _files;

    public Task UploadAsync(NamedStreamUpload picture, CancellationToken cancellationToken = default)
    {
        if (_failuresRemaining > 0)
        {
            _failuresRemaining--;
            throw new InvalidOperationException("Simulated upload failure.");
        }

        using var buffer = new MemoryStream();
        picture.Content.CopyTo(buffer);
        _files[picture.FileName] = buffer.ToArray();
        return Task.CompletedTask;
    }

    public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}

internal sealed class InMemoryCatalogSeedFileProvider : ICatalogSeedFileProvider
{
    private readonly byte[]? _brands;
    private readonly byte[]? _types;
    private readonly byte[]? _items;
    private readonly byte[]? _archive;

    public InMemoryCatalogSeedFileProvider(string? brandsCsv, string? typesCsv, string? itemsCsv, byte[]? archiveBytes)
    {
        _brands = Encode(brandsCsv);
        _types = Encode(typesCsv);
        _items = Encode(itemsCsv);
        _archive = archiveBytes;
    }

    public Stream? OpenCatalogBrandsCsv() => Clone(_brands);

    public Stream? OpenCatalogTypesCsv() => Clone(_types);

    public Stream? OpenCatalogItemsCsv() => Clone(_items);

    public Stream? OpenCatalogItemsArchive() => Clone(_archive);

    private static byte[]? Encode(string? text) => text == null ? null : Encoding.UTF8.GetBytes(text);

    private static Stream? Clone(byte[]? bytes) =>
        bytes == null ? null : new MemoryStream(bytes, writable: false);
}

internal static class TestCatalogSeedFiles
{
    public const string BrandsCsv = "catalogbrand\r\nContoso\r\nFabrikam\r\n";
    public const string TypesCsv = "catalogtype\r\nPoster\r\nSticker\r\n";
    public const string ItemsCsv =
        "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
        "Poster,Contoso,Custom item,Custom Item,42.50,custom.png\r\n";

    public static byte[] CreateArchive(params (string name, byte[] content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                var zipEntry = archive.CreateEntry(entry.name);
                using var entryStream = zipEntry.Open();
                entryStream.Write(entry.content, 0, entry.content.Length);
            }
        }

        return buffer.ToArray();
    }
}

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    private readonly MsSqlTestcontainer _container;
    private readonly string _databaseName;

    private SqlServerTestDatabase(MsSqlTestcontainer container, string databaseName, string connectionString)
    {
        _container = container;
        _databaseName = databaseName;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<SqlServerTestDatabase> CreateAsync()
    {
        var container = CatalogIntegrationTestEnvironment.SqlServerContainer
            ?? throw new InvalidOperationException("SQL Server container is not initialized.");
        var databaseName = "Catalog" + Guid.NewGuid().ToString("N");
        var masterConnection = container.ConnectionString;

        await using (var connection = new SqlConnection(masterConnection))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        var builder = new SqlConnectionStringBuilder(masterConnection)
        {
            InitialCatalog = databaseName
        };

        return new SqlServerTestDatabase(container, databaseName, builder.ConnectionString);
    }

    public async Task ExecuteDeploymentAsync()
    {
        await ExecuteAsync(CatalogSchemaScripts.Deployment).ConfigureAwait(false);
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await using var connection = new SqlConnection(_container.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @name)
            BEGIN
                DECLARE @sql nvarchar(max) =
                    'ALTER DATABASE [' + @name + '] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [' + @name + ']';
                EXEC (@sql);
            END
            """;
        command.Parameters.AddWithValue("@name", _databaseName);
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
#endif
