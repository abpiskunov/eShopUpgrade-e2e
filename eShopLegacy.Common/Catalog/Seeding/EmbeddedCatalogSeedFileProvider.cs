using System.IO;
using System.Reflection;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public sealed class EmbeddedCatalogSeedFileProvider : ICatalogSeedFileProvider
{
    public static EmbeddedCatalogSeedFileProvider Instance { get; } = new();

    private readonly Assembly _assembly = typeof(EmbeddedCatalogSeedFileProvider).GetTypeInfo().Assembly;
    private const string ResourcePrefix = "eShopLegacy.Common.Resources.Setup.";

    private EmbeddedCatalogSeedFileProvider()
    {
    }

    public Stream? OpenCatalogBrandsCsv() => Open("CatalogBrands.csv");

    public Stream? OpenCatalogTypesCsv() => Open("CatalogTypes.csv");

    public Stream? OpenCatalogItemsCsv() => Open("CatalogItems.csv");

    public Stream? OpenCatalogItemsArchive() => Open("CatalogItems.zip");

    private Stream? Open(string fileName)
    {
        return _assembly.GetManifestResourceStream($"{ResourcePrefix}{fileName}");
    }
}
