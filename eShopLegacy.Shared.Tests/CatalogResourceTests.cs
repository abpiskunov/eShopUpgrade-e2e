using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using eShopLegacy.Catalog.Seeding;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace eShopLegacy.Shared.Tests;

[TestClass]
public class CatalogResourceTests
{
    [TestMethod]
    public void EmbeddedProvider_ExposesSetupResources()
    {
        AssertHasBytes(EmbeddedCatalogSeedFileProvider.Instance.OpenCatalogBrandsCsv());
        AssertHasBytes(EmbeddedCatalogSeedFileProvider.Instance.OpenCatalogTypesCsv());
        AssertHasBytes(EmbeddedCatalogSeedFileProvider.Instance.OpenCatalogItemsCsv());
        AssertHasBytes(EmbeddedCatalogSeedFileProvider.Instance.OpenCatalogItemsArchive());
    }

    [TestMethod]
    public void CatalogSequenceScripts_MatchLegacyMetadata()
    {
        AssertSequenceScript(CatalogSequenceScripts.CatalogItem, "[dbo].[catalog_hilo]", "dbo.catalog_hilo");
        AssertSequenceScript(CatalogSequenceScripts.CatalogBrand, "[dbo].[catalog_brand_hilo]", "dbo.catalog_brand_hilo");
        AssertSequenceScript(CatalogSequenceScripts.CatalogType, "[dbo].[catalog_type_hilo]", "dbo.catalog_type_hilo");
    }

    private static void AssertHasBytes(Stream? stream)
    {
        Assert.IsNotNull(stream);
        using (stream)
        {
            Assert.IsTrue(stream.Length > 0);
        }
    }

    private static void AssertSequenceScript(string sql, params string[] expectedNames)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(sql));
        StringAssert.Contains(sql, "CREATE SEQUENCE");
        Assert.IsTrue(expectedNames.Any(name =>
                sql.Contains(name, StringComparison.OrdinalIgnoreCase)),
            $"Sequence declaration did not contain any of the expected names: {string.Join(", ", expectedNames)}");
        StringAssert.Contains(sql, "INCREMENT BY 10");
        StringAssert.DoesNotMatch(sql, new Regex("DROP\\s+SEQUENCE", RegexOptions.IgnoreCase));
    }
}
