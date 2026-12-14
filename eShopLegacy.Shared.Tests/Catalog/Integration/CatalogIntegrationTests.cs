#if NET10_0_OR_GREATER
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests.Catalog.Integration;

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

    [TestMethod]
    public async Task Deployment_preserves_catalog_metadata()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);
        var before = await CatalogMetadataSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        await database.ExecuteDeploymentAsync().ConfigureAwait(false);
        var after = await CatalogMetadataSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);

        CollectionAssert.AreEqual(before.Columns.ToList(), after.Columns.ToList());
        CollectionAssert.AreEqual(before.ForeignKeys.ToList(), after.ForeignKeys.ToList());
        CollectionAssert.AreEqual(before.Sequences.ToList(), after.Sequences.ToList());
    }

    [TestMethod]
    public async Task Deployment_detects_incompatible_schema_changes()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        // simulate a manual change that violates the EF6 metadata contract
        await database.ExecuteAsync("ALTER TABLE dbo.Catalog ALTER COLUMN Price decimal(10, 2) NOT NULL;")
            .ConfigureAwait(false);

        var failure = await Assert.ThrowsExceptionAsync<SqlException>(
            () => database.ExecuteDeploymentAsync()).ConfigureAwait(false);
        StringAssert.Contains(failure.Message, "CatalogSchema", StringComparison.OrdinalIgnoreCase);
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

        await Task.WhenAll(
            InsertWithEfCoreAsync(database.ConnectionString, 24, "EFCORE-A"),
            InsertWithLegacyAsync(database.ConnectionString, 24, "LEGACY-A")).ConfigureAwait(false);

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
        StringAssert.Contains(overflow.Message, "Sequence allocation would exceed the maximum Int32 value.", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Legacy_block_reservation_detects_int32_overflow()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);
        var initializer = CatalogTestHelpers.CreateInitializationService(database.ConnectionString);
        await initializer.InitializeAsync().ConfigureAwait(false);
        await database.ExecuteAsync("DELETE FROM dbo.Catalog;").ConfigureAwait(false);
        await database.ExecuteAsync("ALTER SEQUENCE dbo.catalog_hilo RESTART WITH 2147483640;").ConfigureAwait(false);

        var overflow = await Assert.ThrowsExceptionAsync<OverflowException>(
            () => InsertWithLegacyAsync(database.ConnectionString, 5, "LEGACY-OVERFLOW")).ConfigureAwait(false);
        StringAssert.Contains(overflow.Message, "Sequence allocation would exceed the maximum Int32 value.", StringComparison.Ordinal);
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
            throw new OverflowException("Sequence allocation would exceed the maximum Int32 value.");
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
    public async Task Custom_initialization_is_repeatable_without_duplicates()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("png1"))));
        var storage = new RecordingPictureStorage();
        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(storage));

        await initializer.InitializeAsync().ConfigureAwait(false);
        await initializer.InitializeAsync().ConfigureAwait(false);

        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(1, snapshot.Items.Count);
        CollectionAssert.AreEquivalent(
            new[] { "custom.png" },
            storage.Files.Keys.ToArray(),
            "Picture sink should only overwrite provided entries.");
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
    public async Task Invalid_customization_csv_rolls_back_and_reports_failure()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        const string invalidItems =
            "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
            "Poster,UnknownBrand,Bad item,Bad,42.50,bad.png\r\n";
        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            invalidItems,
            TestCatalogSeedFiles.CreateArchive(("bad.png", Encoding.UTF8.GetBytes("bad"))));

        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(new RecordingPictureStorage()));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => initializer.InitializeAsync()).ConfigureAwait(false);
        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(0, snapshot.Items.Count, "Invalid CSV must fully roll back.");
    }

    [TestMethod]
    public async Task UseMockData_bypasses_initialization()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var initializer = CatalogTestHelpers.CreateInitializationService(
            database.ConnectionString,
            new CatalogSeedOptions(),
            provider: EmbeddedCatalogSeedFileProvider.Instance,
            pictureSink: NullCatalogPictureSink.Instance,
            new CatalogInitializationOptions { UseMockData = true });

        await initializer.InitializeAsync().ConfigureAwait(false);
        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(0, snapshot.Items.Count);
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
#endif
