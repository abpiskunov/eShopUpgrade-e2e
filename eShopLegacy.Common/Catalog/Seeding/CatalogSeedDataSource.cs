using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using eShopLegacyMVC.Models;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public sealed class CatalogSeedDataSource
{
    private readonly CatalogSeedOptions _options;
    private readonly ICatalogSeedFileProvider _fileProvider;

    public CatalogSeedDataSource(CatalogSeedOptions options, ICatalogSeedFileProvider fileProvider)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _fileProvider = fileProvider ?? throw new ArgumentNullException(nameof(fileProvider));
    }

    public IReadOnlyList<CatalogType> GetCatalogTypes()
    {
        if (!_options.UseCustomizationData)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogTypes());
        }

        using var stream = _fileProvider.OpenCatalogTypesCsv();
        if (stream == null)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogTypes());
        }

        return CatalogCsvParser.ReadCatalogTypes(stream);
    }

    public IReadOnlyList<CatalogBrand> GetCatalogBrands()
    {
        if (!_options.UseCustomizationData)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogBrands());
        }

        using var stream = _fileProvider.OpenCatalogBrandsCsv();
        if (stream == null)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogBrands());
        }

        return CatalogCsvParser.ReadCatalogBrands(stream);
    }

    public IReadOnlyList<CatalogItem> GetCatalogItems(
        IReadOnlyDictionary<string, int> catalogTypeLookup,
        IReadOnlyDictionary<string, int> catalogBrandLookup)
    {
        if (catalogTypeLookup == null)
        {
            throw new ArgumentNullException(nameof(catalogTypeLookup));
        }

        if (catalogBrandLookup == null)
        {
            throw new ArgumentNullException(nameof(catalogBrandLookup));
        }

        if (!_options.UseCustomizationData)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogItems());
        }

        using var stream = _fileProvider.OpenCatalogItemsCsv();
        if (stream == null)
        {
            return Materialize(CatalogSeedDefaults.GetPreconfiguredCatalogItems());
        }

        return CatalogCsvParser.ReadCatalogItems(stream, catalogTypeLookup, catalogBrandLookup);
    }

    public void ReplacePicturesFromArchive(ICatalogPictureSink pictureSink)
    {
        if (!_options.UseCustomizationData)
        {
            return;
        }

        if (pictureSink == null)
        {
            throw new ArgumentNullException(nameof(pictureSink));
        }

        using var stream = _fileProvider.OpenCatalogItemsArchive();
        if (stream == null)
        {
            throw new InvalidOperationException("CatalogItems.zip is required when UseCustomizationData is enabled.");
        }

        pictureSink.ReplacePicturesFromArchive(stream);
    }

    private static IReadOnlyList<T> Materialize<T>(IEnumerable<T> source)
    {
        return source.ToList();
    }
}
