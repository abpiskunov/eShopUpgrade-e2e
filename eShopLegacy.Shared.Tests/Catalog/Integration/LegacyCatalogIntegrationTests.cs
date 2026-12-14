#if NET472
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Seeding;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests.Catalog.Integration;

[TestClass]
public sealed class LegacyCatalogIntegrationTests
{
    [TestMethod]
    public async Task Legacy_seeder_populates_catalog_tables()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        using (var context = LegacyCatalogTestHelpers.CreateContext(database.ConnectionString))
        {
            var seeder = LegacyCatalogTestHelpers.CreateSeeder(new CatalogSeedOptions { UseCustomizationData = false });
            seeder.Seed(context);
        }

        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.IsTrue(snapshot.Brands.Count > 0);
        Assert.IsTrue(snapshot.Types.Count > 0);
        Assert.IsTrue(snapshot.Items.Count > 0);
    }

    [TestMethod]
    public async Task Legacy_customization_seed_requires_archive_and_rolls_back()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        using (var context = LegacyCatalogTestHelpers.CreateContext(database.ConnectionString))
        {
            var provider = new InMemoryCatalogSeedFileProvider(
                TestCatalogSeedFiles.BrandsCsv,
                TestCatalogSeedFiles.TypesCsv,
                TestCatalogSeedFiles.ItemsCsv,
                archiveBytes: null);
            var seeder = LegacyCatalogTestHelpers.CreateSeeder(
                new CatalogSeedOptions { UseCustomizationData = true },
                provider,
                new BlobCatalogPictureSink(new RecordingPictureStorage()));

            Assert.ThrowsException<InvalidOperationException>(() => seeder.Seed(context));
        }

        var snapshot = await CatalogStateSnapshot.CaptureAsync(database.ConnectionString).ConfigureAwait(false);
        Assert.AreEqual(0, snapshot.Items.Count);
    }

    [TestMethod]
    public async Task Legacy_customization_seed_uploads_archive_entries()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        var archive = TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("png1")));
        using (var context = LegacyCatalogTestHelpers.CreateContext(database.ConnectionString))
        {
            var provider = new InMemoryCatalogSeedFileProvider(
                TestCatalogSeedFiles.BrandsCsv,
                TestCatalogSeedFiles.TypesCsv,
                TestCatalogSeedFiles.ItemsCsv,
                archive);
            var sinkStorage = new RecordingPictureStorage();
            var seeder = LegacyCatalogTestHelpers.CreateSeeder(
                new CatalogSeedOptions { UseCustomizationData = true },
                provider,
                new BlobCatalogPictureSink(sinkStorage));

            seeder.Seed(context);
            CollectionAssert.AreEquivalent(new[] { "custom.png" }, sinkStorage.Files.Keys.ToList());
        }
    }

    [TestMethod]
    public async Task CatalogSequenceExecutor_supports_schema_qualified_names_and_reports_overflow()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync().ConfigureAwait(false);
        await database.ExecuteDeploymentAsync().ConfigureAwait(false);

        using (var context = LegacyCatalogTestHelpers.CreateContext(database.ConnectionString))
        {
            var next = CatalogSequenceExecutor.FetchNextValue(context.Database, "[dbo].[catalog_hilo]");
            Assert.IsTrue(next > 0);
        }

        await database.ExecuteAsync("ALTER SEQUENCE dbo.catalog_hilo RESTART WITH 2147483647;").ConfigureAwait(false);

        using (var context = LegacyCatalogTestHelpers.CreateContext(database.ConnectionString))
        {
            var ex = Assert.ThrowsException<OverflowException>(() =>
                CatalogSequenceExecutor.FetchNextValue(context.Database, CatalogSequenceNames.CatalogItems));
            StringAssert.Contains(ex.Message, "Sequence allocation would exceed the maximum Int32 value.", StringComparison.Ordinal);
        }
    }
}
#endif
