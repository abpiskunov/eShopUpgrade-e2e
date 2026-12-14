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
        _ = itemSequence ?? throw new ArgumentNullException(nameof(itemSequence));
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

        var dataSource = new CatalogSeedDataSource(_seedOptions, _fileProvider);
        var executionStrategy = preflightContext.Database.CreateExecutionStrategy();

        await executionStrategy.ExecuteAsync(async () =>
        {
            await using var seedingContext = CreateContext();
            seedingContext.Database.SetCommandTimeout(_initializationOptions.CommandTimeout);

            await using var transaction = await seedingContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            await seedingContext.Database.ExecuteSqlRawAsync(
                CatalogSchemaScripts.Preflight, cancellationToken).ConfigureAwait(false);
            var hasItems = await seedingContext.CatalogItems.AnyAsync(cancellationToken).ConfigureAwait(false);
            var hasBrands = await seedingContext.CatalogBrands.AnyAsync(cancellationToken).ConfigureAwait(false);
            var hasTypes = await seedingContext.CatalogTypes.AnyAsync(cancellationToken).ConfigureAwait(false);
            if (hasItems && hasBrands && hasTypes)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            if (hasItems || hasBrands || hasTypes)
            {
                throw new InvalidOperationException("Partial catalog data exists. Reconcile it through the deployment owner; initialization never deletes or merges existing rows.");
            }

            await SeedAsync(seedingContext, dataSource, cancellationToken).ConfigureAwait(false);

            // Upload before commit: failure rolls back all seed rows; retries overwrite only seed names.
            dataSource.ReplacePicturesFromArchive(_pictureSink);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private CatalogDbContext CreateContext()
    {
        return new CatalogDbContext(_dbContextOptions);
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
            "CatalogType",
            (entity, id) => entity.Id = id,
            cancellationToken).ConfigureAwait(false);

        await InsertSequentialEntitiesAsync(
            context,
            context.CatalogBrands,
            dataSource.GetCatalogBrands(),
            CatalogSequenceNames.CatalogBrands,
            "CatalogBrand",
            (entity, id) => entity.Id = id,
            cancellationToken).ConfigureAwait(false);

        var catalogTypeLookup = await context.CatalogTypes.AsNoTracking()
            .ToDictionaryAsync(t => t.Type, t => t.Id, cancellationToken).ConfigureAwait(false);
        var catalogBrandLookup = await context.CatalogBrands.AsNoTracking()
            .ToDictionaryAsync(b => b.Brand, b => b.Id, cancellationToken).ConfigureAwait(false);

        var catalogItems = dataSource.GetCatalogItems(catalogTypeLookup, catalogBrandLookup);
        using var itemCsv = _seedOptions.UseCustomizationData ? _fileProvider.OpenCatalogItemsCsv() : null;
        if (!_seedOptions.UseCustomizationData || itemCsv == null)
        {
            var defaultTypes = new Dictionary<int, string>();
            foreach (var type in CatalogSeedDefaults.GetPreconfiguredCatalogTypes())
                defaultTypes.Add(type.Id, type.Type);
            var defaultBrands = new Dictionary<int, string>();
            foreach (var brand in CatalogSeedDefaults.GetPreconfiguredCatalogBrands())
                defaultBrands.Add(brand.Id, brand.Brand);
            foreach (var item in catalogItems)
            {
                item.CatalogTypeId = catalogTypeLookup[defaultTypes[item.CatalogTypeId]];
                item.CatalogBrandId = catalogBrandLookup[defaultBrands[item.CatalogBrandId]];
            }
        }
        if (catalogItems.Count == 0)
            throw new InvalidOperationException("Seed input must contain catalog items.");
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

        var sequence = new CatalogItemHiLoSequence();
        foreach (var item in catalogItems)
        {
            item.Id = sequence.GetNextValue(
                () => CatalogSequenceExecutor.FetchNextValue(context.Database, CatalogSequenceNames.CatalogItems));

            await context.CatalogItems.AddAsync(item, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task InsertSequentialEntitiesAsync<TEntity>(
        CatalogDbContext context,
        DbSet<TEntity> set,
        IReadOnlyList<TEntity> entities,
        string sequenceName,
        string tableName,
        Action<TEntity, int> assignId,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        if (entities.Count == 0)
        {
            throw new InvalidOperationException($"Seed input must contain {tableName} rows.");
        }

        var sequence = new CatalogItemHiLoSequence();
        foreach (var entity in entities)
        {
            var id = sequence.GetNextValue(() =>
                CatalogSequenceExecutor.FetchNextValue(context.Database, sequenceName));
            assignId(entity, id);
            await set.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        }
        var enableIdentity = tableName == "CatalogType"
            ? "SET IDENTITY_INSERT [dbo].[CatalogType] ON" : "SET IDENTITY_INSERT [dbo].[CatalogBrand] ON";
        var disableIdentity = tableName == "CatalogType"
            ? "SET IDENTITY_INSERT [dbo].[CatalogType] OFF" : "SET IDENTITY_INSERT [dbo].[CatalogBrand] OFF";
        await context.Database.ExecuteSqlRawAsync(enableIdentity, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync(disableIdentity, cancellationToken).ConfigureAwait(false);
    }
}
#endif
