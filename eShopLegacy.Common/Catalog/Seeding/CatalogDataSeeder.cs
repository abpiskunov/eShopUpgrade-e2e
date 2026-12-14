#if NET472
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using eShopLegacyMVC.Models;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public class CatalogDataSeeder
{
    private readonly CatalogSeedOptions _options;
    private readonly ICatalogSeedFileProvider _fileProvider;
    private readonly ICatalogPictureSink _pictureSink;
    private readonly CatalogItemHiLoSequence _itemSequence;

    public CatalogDataSeeder(
        CatalogSeedOptions options,
        ICatalogSeedFileProvider fileProvider,
        ICatalogPictureSink pictureSink,
        CatalogItemHiLoSequence itemSequence)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _fileProvider = fileProvider ?? throw new ArgumentNullException(nameof(fileProvider));
        _pictureSink = pictureSink ?? throw new ArgumentNullException(nameof(pictureSink));
        _itemSequence = itemSequence ?? throw new ArgumentNullException(nameof(itemSequence));
    }

    public void Seed(DbContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        CatalogSequenceInstaller.EnsureSequences(context.Database);

        var dataSource = new CatalogSeedDataSource(_options, _fileProvider);

        var catalogTypes = dataSource.GetCatalogTypes();
        InsertSequentialEntities(
            context,
            context.Set<CatalogType>(),
            catalogTypes,
            CatalogSequenceNames.CatalogTypes,
            (entity, id) => entity.Id = id);

        var catalogBrands = dataSource.GetCatalogBrands();
        InsertSequentialEntities(
            context,
            context.Set<CatalogBrand>(),
            catalogBrands,
            CatalogSequenceNames.CatalogBrands,
            (entity, id) => entity.Id = id);

        context.SaveChanges();

        var catalogTypeLookup = context.Set<CatalogType>().ToDictionary(t => t.Type, t => t.Id);
        var catalogBrandLookup = context.Set<CatalogBrand>().ToDictionary(b => b.Brand, b => b.Id);

        var catalogItems = dataSource.GetCatalogItems(catalogTypeLookup, catalogBrandLookup);
        InsertCatalogItems(context, catalogItems);
        context.SaveChanges();

        dataSource.ReplacePicturesFromArchive(_pictureSink);
    }

    private void InsertCatalogItems(DbContext context, IReadOnlyList<CatalogItem> catalogItems)
    {
        if (catalogItems.Count == 0)
        {
            return;
        }

        foreach (var item in catalogItems)
        {
            item.Id = _itemSequence.GetNextValue(
                () => CatalogSequenceExecutor.FetchNextValue(context.Database, CatalogSequenceNames.CatalogItems));

            context.Set<CatalogItem>().Add(item);
        }
    }

    private static void InsertSequentialEntities<TEntity>(
        DbContext context,
        DbSet<TEntity> set,
        IReadOnlyList<TEntity> entities,
        string sequenceName,
        Action<TEntity, int> assignId)
        where TEntity : class
    {
        if (entities.Count == 0)
        {
            return;
        }

        var nextId = CatalogSequenceExecutor.FetchNextValue(context.Database, sequenceName);
        foreach (var entity in entities)
        {
            assignId(entity, nextId++);
            set.Add(entity);
        }
    }
}
#endif
