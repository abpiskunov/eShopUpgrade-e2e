#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace eShopLegacy.Catalog.Initialization;

public sealed class CatalogInitializationService
{
    private readonly DbContextOptions<CatalogDbContext> _dbContextOptions;
    private readonly CatalogSeedOptions _seedOptions;
    private readonly ICatalogSeedFileProvider _fileProvider;
    private readonly ICatalogPictureSink _pictureSink;
    private readonly CatalogItemHiLoSequence _itemSequence;
    private readonly CatalogInitializationOptions _initializationOptions;

    public CatalogInitializationService(
        DbContextOptions<CatalogDbContext> dbContextOptions,
        CatalogSeedOptions seedOptions,
        ICatalogSeedFileProvider fileProvider,
        ICatalogPictureSink pictureSink,
        CatalogItemHiLoSequence itemSequence,
        CatalogInitializationOptions initializationOptions)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
        _seedOptions = seedOptions ?? throw new ArgumentNullException(nameof(seedOptions));
        _fileProvider = fileProvider ?? throw new ArgumentNullException(nameof(fileProvider));
        _pictureSink = pictureSink ?? throw new ArgumentNullException(nameof(pictureSink));
        _itemSequence = itemSequence ?? throw new ArgumentNullException(nameof(itemSequence));
        _initializationOptions = initializationOptions ?? throw new ArgumentNullException(nameof(initializationOptions));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initializationOptions.UseMockData)
        {
            return;
        }

        await using var preflightContext = CreateContext();
        var connectionString = preflightContext.Database.GetConnectionString()
            ?? preflightContext.Database.GetDbConnection().ConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Catalog database connection string is required.");
        }
        await using var initializationLock = await CatalogInitializationLock.AcquireAsync(
            connectionString!,
            _initializationOptions.ApplicationLockResource,
            _initializationOptions.LockTimeout,
            cancellationToken).ConfigureAwait(false);

        preflightContext.Database.SetCommandTimeout(_initializationOptions.CommandTimeout);

        var hasCatalogItems = await preflightContext.CatalogItems.AsNoTracking()
            .AnyAsync(cancellationToken).ConfigureAwait(false);
        if (hasCatalogItems && !_initializationOptions.ForceReinitialize)
        {
            return;
        }

        var dataSource = new CatalogSeedDataSource(_seedOptions, _fileProvider);
        var executionStrategy = preflightContext.Database.CreateExecutionStrategy();

        await executionStrategy.ExecuteAsync(async () =>
        {
            await using var seedingContext = CreateContext();
            seedingContext.Database.SetCommandTimeout(_initializationOptions.CommandTimeout);

            await using var transaction = await seedingContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            await CatalogSequenceInstaller.EnsureSequencesAsync(seedingContext.Database, cancellationToken).ConfigureAwait(false);

            if (_initializationOptions.ForceReinitialize)
            {
                await RemoveExistingCatalogDataAsync(seedingContext, cancellationToken).ConfigureAwait(false);
            }

            await SeedAsync(seedingContext, dataSource, cancellationToken).ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);

        if (_initializationOptions.ReplacePicturesAfterSeeding)
        {
            dataSource.ReplacePicturesFromArchive(_pictureSink);
        }
    }

    private CatalogDbContext CreateContext()
    {
        return new CatalogDbContext(_dbContextOptions);
    }

    private static async Task RemoveExistingCatalogDataAsync(CatalogDbContext context, CancellationToken cancellationToken)
    {
        context.CatalogItems.RemoveRange(context.CatalogItems);
        context.CatalogBrands.RemoveRange(context.CatalogBrands);
        context.CatalogTypes.RemoveRange(context.CatalogTypes);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SeedAsync(
        CatalogDbContext context,
        CatalogSeedDataSource dataSource,
        CancellationToken cancellationToken)
    {
        await InsertSequentialEntitiesAsync(
            context,
            context.CatalogTypes,
            dataSource.GetCatalogTypes(),
            CatalogSequenceNames.CatalogTypes,
            (entity, id) => entity.Id = id,
            cancellationToken).ConfigureAwait(false);

        await InsertSequentialEntitiesAsync(
            context,
            context.CatalogBrands,
            dataSource.GetCatalogBrands(),
            CatalogSequenceNames.CatalogBrands,
            (entity, id) => entity.Id = id,
            cancellationToken).ConfigureAwait(false);

        var catalogTypeLookup = await context.CatalogTypes.AsNoTracking()
            .ToDictionaryAsync(t => t.Type, t => t.Id, cancellationToken).ConfigureAwait(false);
        var catalogBrandLookup = await context.CatalogBrands.AsNoTracking()
            .ToDictionaryAsync(b => b.Brand, b => b.Id, cancellationToken).ConfigureAwait(false);

        var catalogItems = dataSource.GetCatalogItems(catalogTypeLookup, catalogBrandLookup);
        await InsertCatalogItemsAsync(context, catalogItems, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task InsertCatalogItemsAsync(
        CatalogDbContext context,
        IReadOnlyList<CatalogItem> catalogItems,
        CancellationToken cancellationToken)
    {
        if (catalogItems.Count == 0)
        {
            return;
        }

        foreach (var item in catalogItems)
        {
            item.Id = _itemSequence.GetNextValue(
                () => CatalogSequenceExecutor.FetchNextValue(context.Database, CatalogSequenceNames.CatalogItems));

            await context.CatalogItems.AddAsync(item, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task InsertSequentialEntitiesAsync<TEntity>(
        CatalogDbContext context,
        DbSet<TEntity> set,
        IReadOnlyList<TEntity> entities,
        string sequenceName,
        Action<TEntity, int> assignId,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        if (entities.Count == 0)
        {
            return;
        }

        foreach (var entity in entities)
        {
            var id = await CatalogSequenceExecutor.FetchNextValueAsync(
                context.Database,
                sequenceName,
                cancellationToken).ConfigureAwait(false);
            assignId(entity, id);
            await set.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        }
    }
}
#endif
