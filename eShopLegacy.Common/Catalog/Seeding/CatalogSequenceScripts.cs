using System;
using System.IO;
using System.Reflection;

#nullable enable

namespace eShopLegacy.Catalog.Seeding;

internal static class CatalogSequenceScripts
{
    private const string ResourcePrefix = "eShopLegacy.Common.Resources.Sql.";

    public static string CatalogItem => Load("dbo.catalog_hilo.Sequence.sql");
    public static string CatalogBrand => Load("dbo.catalog_brand_hilo.Sequence.sql");
    public static string CatalogType => Load("dbo.catalog_type_hilo.Sequence.sql");

    private static string Load(string name)
    {
        var assembly = typeof(CatalogSequenceScripts).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream($"{ResourcePrefix}{name}");
        if (stream == null)
        {
            throw new InvalidOperationException($"Sequence script '{name}' was not found in embedded resources.");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
