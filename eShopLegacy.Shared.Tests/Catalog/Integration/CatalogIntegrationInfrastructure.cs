using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Models;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

#if NET10_0_OR_GREATER
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Initialization;
using Microsoft.EntityFrameworkCore;
#endif

#if NET472
using System.Data.Entity;
using eShopLegacy.Catalog.Configuration;
#endif

namespace eShopLegacy.Shared.Tests.Catalog.Integration;

internal static class CatalogIntegrationTestEnvironment
{
    private const string SqlServerPassword = "yourStrong(!)Password1";
    private static readonly object ContainerLock = new();
    private static MsSqlTestcontainer? _sqlServerContainer;

    public static MsSqlTestcontainer? SqlServerContainer
    {
        get
        {
            lock (ContainerLock)
            {
                return _sqlServerContainer;
            }
        }
    }

    [AssemblyInitialize]
    public static async Task Initialize(TestContext context)
    {
        var configuration = new MsSqlTestcontainerConfiguration
        {
            Password = SqlServerPassword
        };

        var container = new TestcontainersBuilder<MsSqlTestcontainer>()
            .WithDatabase(configuration)
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithCleanUp(true)
            .Build();

        try
        {
            await container.StartAsync().ConfigureAwait(false);

            lock (ContainerLock)
            {
                _sqlServerContainer = container;
            }
        }
        catch
        {
            await container.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        MsSqlTestcontainer? container;
        lock (ContainerLock)
        {
            container = _sqlServerContainer;
            _sqlServerContainer = null;
        }

        if (container != null)
        {
            await container.DisposeAsync().ConfigureAwait(false);
        }
    }
}

internal static class IntegrationTestRequirements
{
    public static void RequireContainers()
    {
        if (CatalogIntegrationTestEnvironment.SqlServerContainer == null)
        {
            Assert.Inconclusive("Docker-based SQL Server container is not available.");
        }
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
        IntegrationTestRequirements.RequireContainers();
        var container = CatalogIntegrationTestEnvironment.SqlServerContainer
            ?? throw new InvalidOperationException("SQL Server container is not initialized.");
        var databaseName = "Catalog" + Guid.NewGuid().ToString("N");
        var masterConnection = container.ConnectionString;

#if NET10_0_OR_GREATER
        await using (var connection = new SqlConnection(masterConnection))
#else
        using (var connection = new SqlConnection(masterConnection))
#endif
        {
            await connection.OpenAsync().ConfigureAwait(false);
#if NET10_0_OR_GREATER
#if NET10_0_OR_GREATER
#if NET10_0_OR_GREATER
#if NET10_0_OR_GREATER
#if NET10_0_OR_GREATER
            await using var command = connection.CreateCommand();
#else
            using var command = connection.CreateCommand();
#endif
#else
            using var command = connection.CreateCommand();
#endif
#else
            using var command = connection.CreateCommand();
#endif
#else
            using var command = connection.CreateCommand();
#endif
#else
            using var command = connection.CreateCommand();
#endif
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        var builder = new SqlConnectionStringBuilder(masterConnection)
        {
            InitialCatalog = databaseName
        };

        return new SqlServerTestDatabase(container, databaseName, builder.ConnectionString);
    }

    public Task ExecuteDeploymentAsync() => ExecuteAsync(CatalogSchemaScripts.Deployment);

    public async Task ExecuteAsync(string sql)
    {
#if NET10_0_OR_GREATER
        await using var connection = new SqlConnection(ConnectionString);
#else
        using var connection = new SqlConnection(ConnectionString);
#endif
        await connection.OpenAsync().ConfigureAwait(false);
#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
        command.CommandText = sql;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
#if NET10_0_OR_GREATER
        await using var connection = new SqlConnection(_container.ConnectionString);
#else
        using var connection = new SqlConnection(_container.ConnectionString);
#endif
        await connection.OpenAsync().ConfigureAwait(false);
#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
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

internal sealed record CatalogState(
    IReadOnlyList<CatalogPrincipalSnapshot> Brands,
    IReadOnlyList<CatalogPrincipalSnapshot> Types,
    IReadOnlyList<CatalogItemSnapshot> Items);

internal sealed record CatalogPrincipalSnapshot(int Id, string Name);

internal sealed record CatalogItemSnapshot(
    int Id,
    int BrandId,
    int TypeId,
    decimal Price,
    string Name,
    string Description,
    string PictureFileName,
    int AvailableStock,
    int RestockThreshold,
    int MaxStockThreshold,
    bool OnReorder);

internal static class CatalogStateSnapshot
{
    public static async Task<CatalogState> CaptureAsync(string connectionString)
    {
#if NET10_0_OR_GREATER
        await using var connection = new SqlConnection(connectionString);
#else
        using var connection = new SqlConnection(connectionString);
#endif
        await connection.OpenAsync().ConfigureAwait(false);

        var brands = await ReadCollectionAsync(connection, """
            SELECT Id, Brand FROM dbo.CatalogBrand ORDER BY Id
            """, reader => new CatalogPrincipalSnapshot(reader.GetInt32(0), reader.GetString(1))).ConfigureAwait(false);

        var types = await ReadCollectionAsync(connection, """
            SELECT Id, Type FROM dbo.CatalogType ORDER BY Id
            """, reader => new CatalogPrincipalSnapshot(reader.GetInt32(0), reader.GetString(1))).ConfigureAwait(false);

        var items = await ReadCollectionAsync(connection, """
            SELECT Id, CatalogBrandId, CatalogTypeId, Price, Name, Description, PictureFileName,
                   AvailableStock, RestockThreshold, MaxStockThreshold, OnReorder
            FROM dbo.Catalog ORDER BY Id
            """,
            reader => new CatalogItemSnapshot(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetDecimal(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                reader.GetInt32(7),
                reader.GetInt32(8),
                reader.GetInt32(9),
                reader.GetBoolean(10))).ConfigureAwait(false);

        return new CatalogState(brands, types, items);
    }

    private static async Task<IReadOnlyList<T>> ReadCollectionAsync<T>(
        SqlConnection connection,
        string sql,
        Func<SqlDataReader, T> projector)
    {
#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
        command.CommandText = sql;
        command.CommandTimeout = 60;

        var results = new List<T>();
#if NET10_0_OR_GREATER
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#else
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#endif
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            results.Add(projector(reader));
        }

        return results;
    }
}

internal sealed record ColumnMetadata(
    string Table,
    string Column,
    string DataType,
    short MaxLength,
    bool IsNullable,
    bool IsIdentity,
    byte Precision,
    byte Scale);

internal sealed record ForeignKeyMetadata(
    string Name,
    string ParentTable,
    string ReferencedTable,
    string ParentColumn,
    string ReferencedColumn,
    byte DeleteAction,
    byte UpdateAction,
    bool IsDisabled,
    bool IsNotTrusted);

internal sealed record SequenceMetadata(
    string Name,
    long StartValue,
    long Increment,
    long MinValue,
    long MaxValue,
    bool IsCycling,
    bool IsExhausted,
    int CacheSize,
    long CurrentValue);

internal sealed record CatalogMetadataSnapshot(
    IReadOnlyList<ColumnMetadata> Columns,
    IReadOnlyList<ForeignKeyMetadata> ForeignKeys,
    IReadOnlyList<SequenceMetadata> Sequences)
{
    public static async Task<CatalogMetadataSnapshot> CaptureAsync(string connectionString)
    {
#if NET10_0_OR_GREATER
        await using var connection = new SqlConnection(connectionString);
#else
        using var connection = new SqlConnection(connectionString);
#endif
        await connection.OpenAsync().ConfigureAwait(false);

        var columns = await ReadColumnsAsync(connection).ConfigureAwait(false);
        var fks = await ReadForeignKeysAsync(connection).ConfigureAwait(false);
        var sequences = await ReadSequencesAsync(connection).ConfigureAwait(false);

        return new CatalogMetadataSnapshot(columns, fks, sequences);
    }

    private static async Task<IReadOnlyList<ColumnMetadata>> ReadColumnsAsync(SqlConnection connection)
    {
        const string sql = """
            SELECT t.name AS TableName,
                   c.name AS ColumnName,
                   TYPE_NAME(c.user_type_id) AS DataType,
                   c.max_length,
                   c.is_nullable,
                   c.is_identity,
                   c.precision,
                   c.scale
            FROM sys.columns c
            JOIN sys.tables t ON t.object_id = c.object_id
            WHERE t.schema_id = SCHEMA_ID('dbo')
              AND t.name IN ('Catalog', 'CatalogBrand', 'CatalogType')
            ORDER BY t.name, c.column_id;
            """;

#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
        command.CommandText = sql;
        command.CommandTimeout = 60;

        var results = new List<ColumnMetadata>();
#if NET10_0_OR_GREATER
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#else
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#endif
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            results.Add(new ColumnMetadata(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt16(3),
                reader.GetBoolean(4),
                reader.GetBoolean(5),
                reader.GetByte(6),
                reader.GetByte(7)));
        }

        return results;
    }

    private static async Task<IReadOnlyList<ForeignKeyMetadata>> ReadForeignKeysAsync(SqlConnection connection)
    {
        const string sql = """
            SELECT fk.name,
                   pt.name AS ParentTable,
                   rt.name AS ReferencedTable,
                   pc.name AS ParentColumn,
                   rc.name AS ReferencedColumn,
                   fk.delete_referential_action,
                   fk.update_referential_action,
                   fk.is_disabled,
                   fk.is_not_trusted
            FROM sys.foreign_keys fk
            JOIN sys.tables pt ON pt.object_id = fk.parent_object_id
            JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
            JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
            JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
            WHERE pt.schema_id = SCHEMA_ID('dbo')
              AND pt.name IN ('Catalog')
            ORDER BY fk.name;
            """;

#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
        command.CommandText = sql;
        command.CommandTimeout = 60;

        var results = new List<ForeignKeyMetadata>();
#if NET10_0_OR_GREATER
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#else
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#endif
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            results.Add(new ForeignKeyMetadata(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetByte(5),
                reader.GetByte(6),
                reader.GetBoolean(7),
                reader.GetBoolean(8)));
        }

        return results;
    }

    private static async Task<IReadOnlyList<SequenceMetadata>> ReadSequencesAsync(SqlConnection connection)
    {
        const string sql = """
            SELECT name,
                   start_value,
                   increment,
                   minimum_value,
                   maximum_value,
                   is_cycling,
                   is_exhausted,
                   cache_size,
                   current_value
            FROM sys.sequences
            WHERE schema_id = SCHEMA_ID('dbo')
              AND name IN ('catalog_hilo', 'catalog_brand_hilo', 'catalog_type_hilo')
            ORDER BY name;
            """;

#if NET10_0_OR_GREATER
        await using var command = connection.CreateCommand();
#else
        using var command = connection.CreateCommand();
#endif
        command.CommandText = sql;
        command.CommandTimeout = 60;

        var results = new List<SequenceMetadata>();
#if NET10_0_OR_GREATER
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#else
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
#endif
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            results.Add(new SequenceMetadata(
                reader.GetString(0),
                reader.GetInt64(1),
                reader.GetInt64(2),
                reader.GetInt64(3),
                reader.GetInt64(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6),
                reader.GetInt32(7),
                reader.GetInt64(8)));
        }

        return results;
    }
}

#if NET10_0_OR_GREATER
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
        ICatalogPictureSink? pictureSink = null,
        CatalogInitializationOptions? options = null)
    {
        return new CatalogInitializationService(
            CreateOptions(connectionString),
            seedOptions ?? new CatalogSeedOptions(),
            provider ?? EmbeddedCatalogSeedFileProvider.Instance,
            pictureSink ?? NullCatalogPictureSink.Instance,
            new CatalogItemHiLoSequence(),
            options ?? new CatalogInitializationOptions
            {
                CommandTimeout = TimeSpan.FromSeconds(30),
                LockTimeout = TimeSpan.FromSeconds(30)
            });
    }
}
#endif

#if NET472
internal sealed class LegacyCatalogDbContext : DbContext
{
    public LegacyCatalogDbContext(string connectionString)
        : base(connectionString)
    {
    }

    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<CatalogBrand> CatalogBrands => Set<CatalogBrand>();
    public DbSet<CatalogType> CatalogTypes => Set<CatalogType>();

    protected override void OnModelCreating(DbModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        CatalogModelConfiguration.Configure(modelBuilder);
    }
}

internal static class LegacyCatalogTestHelpers
{
    public static LegacyCatalogDbContext CreateContext(string connectionString) =>
        new(connectionString);

    public static CatalogDataSeeder CreateSeeder(
        CatalogSeedOptions? options = null,
        ICatalogSeedFileProvider? provider = null,
        ICatalogPictureSink? pictureSink = null)
    {
        return new CatalogDataSeeder(
            options ?? new CatalogSeedOptions(),
            provider ?? EmbeddedCatalogSeedFileProvider.Instance,
            pictureSink ?? NullCatalogPictureSink.Instance,
            new CatalogItemHiLoSequence());
    }
}
#endif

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
