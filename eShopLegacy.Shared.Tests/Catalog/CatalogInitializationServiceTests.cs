#if NET10_0_OR_GREATER
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Shared.Tests.Catalog.Integration;
using eShopLegacyMVC.Models;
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

    [TestMethod]
    public async Task Default_initialization_reserves_item_sequence_for_future_writes()
    {
        var options = CreateOptions();
        var recorder = new RecordingSequenceValueSource();
        var service = CreateService(options, sequenceValues: recorder);

        await service.InitializeAsync().ConfigureAwait(false);
        Assert.IsTrue(
            recorder.GetReservationCount(CatalogSequenceNames.CatalogItems) > 0,
            "Seed items must reserve catalog hi/lo blocks.");

        await using var context = new CatalogDbContext(options);
        CatalogSequenceValueSourceRegistry.Set(context, recorder);
        var brandId = await context.CatalogBrands.Select(b => b.Id).FirstAsync().ConfigureAwait(false);
        var typeId = await context.CatalogTypes.Select(t => t.Id).FirstAsync().ConfigureAwait(false);
        context.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = brandId,
            CatalogTypeId = typeId,
            AvailableStock = 1,
            Description = "runtime insert",
            Name = "runtime insert",
            PictureFileName = "runtime.png",
            Price = 9.99m
        });
        await context.SaveChangesAsync().ConfigureAwait(false);

        var ids = await context.CatalogItems.Select(i => i.Id).ToListAsync().ConfigureAwait(false);
        Assert.AreEqual(ids.Count, ids.Distinct().Count(), "Post-seed insert must not duplicate IDs.");
        Assert.AreEqual(13, ids.Count);
    }

    [TestMethod]
    public async Task Value_generator_uses_context_specific_sources()
    {
        var optionsA = CreateOptions();
        var sourceA = new OffsetSequenceValueSource(0);
        await using var contextA = new CatalogDbContext(optionsA);
        CatalogSequenceValueSourceRegistry.Set(contextA, sourceA);
        await SeedPrincipalsAsync(contextA).ConfigureAwait(false);
        contextA.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = 1,
            CatalogTypeId = 1,
            AvailableStock = 1,
            Description = "A",
            Name = "A",
            PictureFileName = "a.png",
            Price = 5
        });
        await contextA.SaveChangesAsync().ConfigureAwait(false);
        Assert.AreEqual(0, contextA.CatalogItems.Single().Id);

        var optionsB = CreateOptions();
        var sourceB = new OffsetSequenceValueSource(1_000);
        await using var contextB = new CatalogDbContext(optionsB);
        CatalogSequenceValueSourceRegistry.Set(contextB, sourceB);
        await SeedPrincipalsAsync(contextB).ConfigureAwait(false);
        contextB.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = 1,
            CatalogTypeId = 1,
            AvailableStock = 1,
            Description = "B",
            Name = "B",
            PictureFileName = "b.png",
            Price = 6
        });
        await contextB.SaveChangesAsync().ConfigureAwait(false);
        Assert.AreEqual(1_000, contextB.CatalogItems.Single().Id);
    }

    [TestMethod]
    public async Task Shared_service_provider_contexts_receive_distinct_hi_lo_blocks()
    {
        var sharedProvider = new ServiceCollection()
            .AddEntityFrameworkInMemoryDatabase()
            .BuildServiceProvider();

        static DbContextOptions<CatalogDbContext> SharedOptions(
            IServiceProvider provider,
            string databaseName)
        {
            return CreateOptions(
                provider,
                new InMemoryDatabaseRoot(),
                databaseName);
        }

        var optionsA = SharedOptions(sharedProvider, "A");
        var optionsB = SharedOptions(sharedProvider, "B");
        var optionsC = SharedOptions(sharedProvider, "C");

        await using var contextA = new CatalogDbContext(optionsA);
        CatalogSequenceValueSourceRegistry.Set(contextA, new OffsetSequenceValueSource(0));
        await SeedPrincipalsAsync(contextA).ConfigureAwait(false);
        contextA.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = 1,
            CatalogTypeId = 1,
            AvailableStock = 1,
            Description = "A",
            Name = "A",
            PictureFileName = "a.png",
            Price = 5
        });
        await contextA.SaveChangesAsync().ConfigureAwait(false);
        Assert.AreEqual(0, contextA.CatalogItems.Single().Id);

        await using var contextB = new CatalogDbContext(optionsB);
        CatalogSequenceValueSourceRegistry.Set(contextB, new OffsetSequenceValueSource(1_000));
        await SeedPrincipalsAsync(contextB).ConfigureAwait(false);
        contextB.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = 1,
            CatalogTypeId = 1,
            AvailableStock = 1,
            Description = "B",
            Name = "B",
            PictureFileName = "b.png",
            Price = 6
        });
        await contextB.SaveChangesAsync().ConfigureAwait(false);
        Assert.AreEqual(1_000, contextB.CatalogItems.Single().Id);

        var recordingSource = new RecordingSequenceValueSource();
        var initializationService = CreateService(
            optionsC,
            sequenceValues: recordingSource);
        await initializationService.InitializeAsync().ConfigureAwait(false);

        await using var initializedContext = new CatalogDbContext(optionsC);
        Assert.AreEqual(12, initializedContext.CatalogItems.Count());
        CatalogSequenceValueSourceRegistry.Set(initializedContext, recordingSource);
        var brandId = await initializedContext.CatalogBrands.Select(b => b.Id).FirstAsync().ConfigureAwait(false);
        var typeId = await initializedContext.CatalogTypes.Select(t => t.Id).FirstAsync().ConfigureAwait(false);
        initializedContext.CatalogItems.Add(new CatalogItem
        {
            CatalogBrandId = brandId,
            CatalogTypeId = typeId,
            AvailableStock = 1,
            Description = "runtime",
            Name = "runtime",
            PictureFileName = "runtime.png",
            Price = 42
        });
        await initializedContext.SaveChangesAsync().ConfigureAwait(false);
        var ids = await initializedContext.CatalogItems.Select(i => i.Id).ToListAsync().ConfigureAwait(false);
        Assert.AreEqual(13, ids.Count);
        Assert.AreEqual(ids.Count, ids.Distinct().Count());
    }

    private static DbContextOptions<CatalogDbContext> CreateOptions(
        IServiceProvider? serviceProvider = null,
        InMemoryDatabaseRoot? root = null,
        string? databaseName = null)
    {
        serviceProvider ??= new ServiceCollection()
            .AddEntityFrameworkInMemoryDatabase()
            .BuildServiceProvider();
        root ??= new InMemoryDatabaseRoot();
        databaseName ??= Guid.NewGuid().ToString("N");

        return new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .UseInternalServiceProvider(serviceProvider)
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
        private readonly ConcurrentDictionary<string, int> _nextValues = new();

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

    private sealed class RecordingSequenceValueSource : ICatalogSequenceValueSource
    {
        private readonly ConcurrentDictionary<string, int> _nextValues = new();
        private readonly ConcurrentDictionary<string, ConcurrentQueue<int>> _reservations = new();

        public int GetReservationCount(string sequenceName) =>
            _reservations.TryGetValue(sequenceName, out var queue) ? queue.Count : 0;

        public int GetNext(DatabaseFacade database, string sequenceName)
        {
            var value = _nextValues.AddOrUpdate(
                sequenceName,
                0,
                (_, current) =>
                {
                    checked
                    {
                        return current + 10;
                    }
                });

            var reservations = _reservations.GetOrAdd(sequenceName, _ => new ConcurrentQueue<int>());
            reservations.Enqueue(value);
            return value;
        }

        public Task<int> GetNextAsync(
            DatabaseFacade database,
            string sequenceName,
            System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GetNext(database, sequenceName));
        }
    }

    private sealed class OffsetSequenceValueSource : ICatalogSequenceValueSource
    {
        private readonly Dictionary<string, int> _nextValues = new();
        private readonly int _firstAllocation;

        public OffsetSequenceValueSource(int firstAllocation)
        {
            _firstAllocation = firstAllocation;
        }

        public int GetNext(DatabaseFacade database, string sequenceName)
        {
            if (!_nextValues.TryGetValue(sequenceName, out var current))
            {
                _nextValues[sequenceName] = _firstAllocation;
                return _firstAllocation;
            }

            checked
            {
                current += 10;
            }

            _nextValues[sequenceName] = current;
            return current;
        }

        public Task<int> GetNextAsync(
            DatabaseFacade database,
            string sequenceName,
            System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GetNext(database, sequenceName));
        }
    }

    private static async Task SeedPrincipalsAsync(CatalogDbContext context)
    {
        context.CatalogBrands.Add(new CatalogBrand { Id = 1, Brand = ".NET" });
        context.CatalogTypes.Add(new CatalogType { Id = 1, Type = "T-Shirt" });
        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
#endif
