using System;
using System.Collections.Generic;
using System.IO;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

public sealed class CompositeCatalogSeedFileProvider : ICatalogSeedFileProvider
{
    private readonly IReadOnlyList<ICatalogSeedFileProvider> _providers;

    public CompositeCatalogSeedFileProvider(params ICatalogSeedFileProvider[] providers)
    {
        if (providers == null || providers.Length == 0)
        {
            throw new ArgumentException("At least one provider is required.", nameof(providers));
        }

        _providers = providers;
    }

    public Stream? OpenCatalogBrandsCsv() => Open(p => p.OpenCatalogBrandsCsv());

    public Stream? OpenCatalogTypesCsv() => Open(p => p.OpenCatalogTypesCsv());

    public Stream? OpenCatalogItemsCsv() => Open(p => p.OpenCatalogItemsCsv());

    public Stream? OpenCatalogItemsArchive() => Open(p => p.OpenCatalogItemsArchive());

    private Stream? Open(Func<ICatalogSeedFileProvider, Stream?> selector)
    {
        foreach (var provider in _providers)
        {
            var stream = selector(provider);
            if (stream != null)
            {
                return stream;
            }
        }

        return null;
    }
}
