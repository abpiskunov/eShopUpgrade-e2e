using System;
using System.IO;
using eShopLegacy.Catalog.Seeding;

#nullable enable

namespace eShopLegacyMVC.Catalog;

public sealed class ContentRootCatalogSeedFileProvider : ICatalogSeedFileProvider
{
    private readonly string _setupPath;

    public ContentRootCatalogSeedFileProvider(string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(contentRootPath))
        {
            throw new ArgumentException("Content root path is required.", nameof(contentRootPath));
        }

        _setupPath = Path.Combine(contentRootPath, "Setup");
    }

    public Stream? OpenCatalogBrandsCsv() => Open("CatalogBrands.csv");

    public Stream? OpenCatalogTypesCsv() => Open("CatalogTypes.csv");

    public Stream? OpenCatalogItemsCsv() => Open("CatalogItems.csv");

    public Stream? OpenCatalogItemsArchive() => Open("CatalogItems.zip");

    private Stream? Open(string fileName)
    {
        var path = Path.Combine(_setupPath, fileName);
        if (!File.Exists(path))
        {
            return null;
        }

        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }
}
