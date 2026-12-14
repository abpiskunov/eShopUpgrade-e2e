using System.IO;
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
    public void CatalogSequenceScripts_AreAccessible()
    {
        AssertSqlContainsKeyStatements(CatalogSequenceScripts.CatalogItem);
        AssertSqlContainsKeyStatements(CatalogSequenceScripts.CatalogBrand);
        AssertSqlContainsKeyStatements(CatalogSequenceScripts.CatalogType);
    }

    private static void AssertHasBytes(Stream? stream)
    {
        Assert.IsNotNull(stream);
        using (stream)
        {
            Assert.IsTrue(stream.Length > 0);
        }
    }

    private static void AssertSqlContainsKeyStatements(string sql)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(sql));
        StringAssert.Contains(sql, "CREATE SEQUENCE");
    }
}
