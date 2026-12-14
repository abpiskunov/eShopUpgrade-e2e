#if NET10_0_OR_GREATER
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Shared.Tests.Catalog.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests.Catalog;

[TestClass]
public sealed class CatalogInitializationServiceTests
{
    [TestMethod]
    public async Task Default_initialization_is_idempotent_without_duplicates()
    {
        var options = CreateOptions();
        var service = CreateService(options);

        await Task.WhenAll(service.InitializeAsync(), service.InitializeAsync()).ConfigureAwait(false);
        await service.InitializeAsync().ConfigureAwait(false);

        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(12, context.CatalogItems.Count());
        Assert.AreEqual(5, context.CatalogBrands.Count());
        Assert.AreEqual(4, context.CatalogTypes.Count());
        Assert.AreEqual(
            context.CatalogItems.Count(),
            context.CatalogItems.Select(i => i.Id).Distinct().Count(),
            "Catalog item IDs must remain unique.");
    }

    [TestMethod]
    public async Task Single_initialization_succeeds()
    {
        var options = CreateOptions();
        var service = CreateService(options);
        await service.InitializeAsync().ConfigureAwait(false);
        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(12, context.CatalogItems.Count());
        Assert.AreEqual(5, context.CatalogBrands.Count());
        Assert.AreEqual(4, context.CatalogTypes.Count());
    }

    [TestMethod]
    public async Task Custom_initialization_uploads_pictures_and_repeats_safely()
    {
        var options = CreateOptions();
        var storage = new RecordingPictureStorage();
        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("png"))));
        var service = CreateService(
            options,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(storage));

        await service.InitializeAsync().ConfigureAwait(false);
        await service.InitializeAsync().ConfigureAwait(false);

        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(1, context.CatalogItems.Count());
        Assert.AreEqual(2, context.CatalogBrands.Count());
        Assert.AreEqual(2, context.CatalogTypes.Count());
        CollectionAssert.AreEqual(new[] { "custom.png" }, storage.Files.Keys.ToArray());
    }

    [TestMethod]
    public async Task Missing_customization_archive_rolls_back()
    {
        var options = CreateOptions();
        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            archiveBytes: null);
        var service = CreateService(
            options,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(new RecordingPictureStorage()));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.InitializeAsync()).ConfigureAwait(false);

        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(0, context.CatalogItems.Count());
        Assert.AreEqual(0, context.CatalogBrands.Count());
        Assert.AreEqual(0, context.CatalogTypes.Count());
    }

    [TestMethod]
    public async Task Invalid_customization_csv_rolls_back()
    {
        const string invalidItems =
            "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
            "Poster,UnknownBrand,Bad item,Bad,42.50,bad.png\r\n";
        var options = CreateOptions();
        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            invalidItems,
            TestCatalogSeedFiles.CreateArchive(("bad.png", Encoding.UTF8.GetBytes("bad"))));
        var service = CreateService(
            options,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(new RecordingPictureStorage()));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.InitializeAsync()).ConfigureAwait(false);

        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(0, context.CatalogItems.Count());
    }

    [TestMethod]
    public async Task Picture_upload_failures_roll_back_until_sink_succeeds()
    {
        var options = CreateOptions();
        var storage = new RecordingPictureStorage(failuresBeforeSuccess: 1);
        var provider = new InMemoryCatalogSeedFileProvider(
            TestCatalogSeedFiles.BrandsCsv,
            TestCatalogSeedFiles.TypesCsv,
            TestCatalogSeedFiles.ItemsCsv,
            TestCatalogSeedFiles.CreateArchive(("custom.png", Encoding.UTF8.GetBytes("bytes"))));
        var service = CreateService(
            options,
            new CatalogSeedOptions { UseCustomizationData = true },
            provider,
            new BlobCatalogPictureSink(storage));

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.InitializeAsync()).ConfigureAwait(false);
        await using (var failedContext = new CatalogDbContext(options))
        {
            Assert.AreEqual(0, failedContext.CatalogItems.Count(), "Failed upload should roll back rows.");
        }

        await service.InitializeAsync().ConfigureAwait(false);
        await using var context = new CatalogDbContext(options);
        Assert.AreEqual(1, context.CatalogItems.Count());
        CollectionAssert.AreEqual(new[] { "custom.png" }, storage.Files.Keys.ToArray());
    }

    private static DbContextOptions<CatalogDbContext> CreateOptions()
    {
        var databaseName = Guid.NewGuid().ToString("N");
        var root = new InMemoryDatabaseRoot();
        var services = new ServiceCollection()
            .AddEntityFrameworkInMemoryDatabase()
            .BuildServiceProvider();
        return new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .UseInternalServiceProvider(services)
            .Options;
    }

    private static CatalogInitializationService CreateService(
        DbContextOptions<CatalogDbContext> options,
        CatalogSeedOptions? seedOptions = null,
        ICatalogSeedFileProvider? provider = null,
        ICatalogPictureSink? pictureSink = null,
        CatalogInitializationOptions? initializationOptions = null,
        ICatalogSequenceValueSource? sequenceValues = null)
    {
        return new CatalogInitializationService(
            options,
            seedOptions ?? new CatalogSeedOptions(),
            provider ?? EmbeddedCatalogSeedFileProvider.Instance,
            pictureSink ?? NullCatalogPictureSink.Instance,
            new CatalogItemHiLoSequence(),
            initializationOptions ?? new CatalogInitializationOptions(),
            sequenceValues ?? new InMemorySequenceValueSource());
    }

    private sealed class InMemorySequenceValueSource : ICatalogSequenceValueSource
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _nextValues = new();

        public int GetNext(DatabaseFacade database, string sequenceName)
        {
            return _nextValues.AddOrUpdate(
                sequenceName,
                0,
                (_, current) =>
                {
                    checked
                    {
                        return current + 10;
                    }
                });
        }

        public Task<int> GetNextAsync(DatabaseFacade database, string sequenceName, System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GetNext(database, sequenceName));
        }
    }
}
#endif
