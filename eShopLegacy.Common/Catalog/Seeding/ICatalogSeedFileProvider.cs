using System.IO;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public interface ICatalogSeedFileProvider
{
    Stream? OpenCatalogBrandsCsv();
    Stream? OpenCatalogTypesCsv();
    Stream? OpenCatalogItemsCsv();
    Stream? OpenCatalogItemsArchive();
}
