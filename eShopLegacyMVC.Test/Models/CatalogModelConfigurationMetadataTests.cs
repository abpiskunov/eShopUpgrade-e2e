using eShopLegacy.Catalog.Infrastructure;
using eShopLegacyMVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Test.Models;

[TestClass]
public sealed class CatalogModelConfigurationMetadataTests
{
    [TestMethod]
    public void CatalogItem_PriceColumn_PreservesPrecision()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(CatalogItem));
        Assert.IsNotNull(entity);
        var price = entity!.FindProperty(nameof(CatalogItem.Price));
        Assert.IsNotNull(price);
        Assert.AreEqual(18, price!.GetPrecision());
        Assert.AreEqual(2, price.GetScale());
    }

    [TestMethod]
    public void CatalogBrandAndType_StringLengthsMatchLegacyLimits()
    {
        using var context = CreateContext();
        var brandProperty = context.Model.FindEntityType(typeof(CatalogBrand))?.FindProperty(nameof(CatalogBrand.Brand));
        var typeProperty = context.Model.FindEntityType(typeof(CatalogType))?.FindProperty(nameof(CatalogType.Type));

        Assert.AreEqual(100, brandProperty?.GetMaxLength());
        Assert.AreEqual(100, typeProperty?.GetMaxLength());
    }

    [TestMethod]
    public void CatalogItemIdentifier_IsGeneratedOnAdd()
    {
        using var context = CreateContext();
        var idProperty = context.Model.FindEntityType(typeof(CatalogItem))?.FindProperty(nameof(CatalogItem.Id));
        Assert.IsNotNull(idProperty);
        Assert.AreEqual(ValueGenerated.OnAdd, idProperty!.ValueGenerated);
    }

    private static CatalogDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        var context = new CatalogDbContext(options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }
}