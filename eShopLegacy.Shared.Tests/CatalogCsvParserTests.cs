using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using eShopLegacy.Catalog.Seeding;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests;

[TestClass]
public class CatalogCsvParserTests
{
    [TestMethod]
    public void ReadCatalogItems_ParsesQuotedValuesAndOptionalColumns()
    {
        const string csv = "catalogtypename,catalogbrandname,description,name,price,picturefilename,availablestock,restockthreshold,maxstockthreshold,onreorder\r\n" +
                           "\"T-Shirt\",\".NET\",\"Multi-line, \"\"quoted\"\" description\",\".NET Bot\",19.50,\"1.png\",\"25\",\"5\",\"50\",\"true\"";

        using var stream = CreateStream(csv);
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "T-Shirt", 1 } };
        var brands = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { ".NET", 2 } };

        var result = CatalogCsvParser.ReadCatalogItems(stream, types, brands);

        Assert.AreEqual(1, result.Count);
        var item = result[0];
        Assert.AreEqual(1, item.CatalogTypeId);
        Assert.AreEqual(2, item.CatalogBrandId);
        Assert.AreEqual(".NET Bot", item.Name);
        Assert.AreEqual("Multi-line, \"quoted\" description", item.Description);
        Assert.AreEqual(19.50m, item.Price);
        Assert.AreEqual("1.png", item.PictureFileName);
        Assert.AreEqual(25, item.AvailableStock);
        Assert.AreEqual(5, item.RestockThreshold);
        Assert.AreEqual(50, item.MaxStockThreshold);
        Assert.IsTrue(item.OnReorder);
    }

    [TestMethod]
    [ExpectedException(typeof(InvalidOperationException))]
    public void ReadCatalogItems_InvalidPrice_Throws()
    {
        const string csv = "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
                           "T-Shirt,.NET,Desc,Name,\"19,50\",pic.png";

        using var stream = CreateStream(csv);
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "T-Shirt", 1 } };
        var brands = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { ".NET", 2 } };

        CatalogCsvParser.ReadCatalogItems(stream, types, brands);
    }

    [TestMethod]
    [ExpectedException(typeof(InvalidOperationException))]
    public void ReadCatalogItems_UnknownCatalogType_Throws()
    {
        const string csv = "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
                           "Unknown,.NET,Desc,Name,19.50,pic.png";

        using var stream = CreateStream(csv);
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var brands = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { ".NET", 2 } };

        CatalogCsvParser.ReadCatalogItems(stream, types, brands);
    }

    [TestMethod]
    [ExpectedException(typeof(InvalidOperationException))]
    public void ReadCatalogItems_MissingRequiredHeader_Throws()
    {
        const string csv = "catalogtypename,catalogbrandname,description,name,picturefilename\r\n" +
                           "T-Shirt,.NET,Desc,Name,pic.png";

        using var stream = CreateStream(csv);
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "T-Shirt", 1 } };
        var brands = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { ".NET", 2 } };

        CatalogCsvParser.ReadCatalogItems(stream, types, brands);
    }

    [TestMethod]
    public void ReadCatalogItems_TrimsWhitespaceInsideQuotedValues()
    {
        const string csv = "catalogtypename,catalogbrandname,description,name,price,picturefilename\r\n" +
                           "\"  T-Shirt  \",\"  .NET  \",Desc,Name,19.50,pic.png";

        using var stream = CreateStream(csv);
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "T-Shirt", 1 } };
        var brands = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { ".NET", 2 } };

        var items = CatalogCsvParser.ReadCatalogItems(stream, types, brands);

        Assert.AreEqual(1, items.Count);
        Assert.AreEqual(1, items[0].CatalogTypeId);
        Assert.AreEqual(2, items[0].CatalogBrandId);
    }

    private static Stream CreateStream(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));
}
