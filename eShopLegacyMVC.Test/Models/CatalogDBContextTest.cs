using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Test.Models;

[TestClass]
public sealed class CatalogDbContextTests
{
    [TestMethod]
    public async Task SavingCatalogItem_PersistsRelationshipsAsync()
    {
        using var fixture = new SqliteCatalogDbContextFixture();
        await using var context = fixture.CreateContext();
        context.CatalogBrands.Add(new CatalogBrand { Id = 10, Brand = "Contoso" });
        context.CatalogTypes.Add(new CatalogType { Id = 20, Type = "Posters" });
        await context.SaveChangesAsync();

        context.CatalogItems.Add(new CatalogItem
        {
            Name = "Poster",
            Price = 9.99m,
            CatalogBrandId = 10,
            CatalogTypeId = 20,
            PictureFileName = "poster.png"
        });
        await context.SaveChangesAsync();

        var stored = await context.CatalogItems.AsNoTracking().SingleAsync();
        Assert.AreEqual(10, stored.CatalogBrandId);
        Assert.AreEqual(20, stored.CatalogTypeId);
        Assert.AreEqual("poster.png", stored.PictureFileName);
    }

    [TestMethod]
    public async Task DeletingBrand_CascadesToCatalogItemsAsync()
    {
        using var fixture = new SqliteCatalogDbContextFixture();
        await using var context = fixture.CreateContext();
        context.CatalogBrands.Add(new CatalogBrand { Id = 11, Brand = "Fabrikam" });
        context.CatalogTypes.Add(new CatalogType { Id = 30, Type = "Accessories" });
        context.CatalogItems.Add(new CatalogItem
        {
            Name = "Bag",
            Price = 49.99m,
            CatalogBrandId = 11,
            CatalogTypeId = 30,
            PictureFileName = "bag.png"
        });
        await context.SaveChangesAsync();

        var brand = await context.CatalogBrands.SingleAsync(b => b.Id == 11);
        context.CatalogBrands.Remove(brand);
        await context.SaveChangesAsync();

        Assert.AreEqual(0, await context.CatalogItems.CountAsync());
    }

    [TestMethod]
    public void ModelConfig_EnforcesPrecisionAndIgnoresPictureUri()
    {
        using var fixture = new SqliteCatalogDbContextFixture();
        using var context = fixture.CreateContext();
        var entity = context.Model.FindEntityType(typeof(CatalogItem));
        Assert.IsNotNull(entity);
        var price = entity!.FindProperty(nameof(CatalogItem.Price));
        Assert.IsNotNull(price);
        Assert.AreEqual(18, price!.GetPrecision());
        Assert.AreEqual(2, price.GetScale());
        Assert.IsNull(entity.FindProperty(nameof(CatalogItem.PictureUri)));
    }

    [TestMethod]
    public void ModelConfig_UsesLegacySchemaNames()
    {
        using var fixture = new SqliteCatalogDbContextFixture();
        using var context = fixture.CreateContext();
        Assert.AreEqual("dbo", context.Model.GetDefaultSchema());
        Assert.AreEqual("Catalog", context.Model.FindEntityType(typeof(CatalogItem))?.GetTableName());
        Assert.AreEqual("CatalogBrand", context.Model.FindEntityType(typeof(CatalogBrand))?.GetTableName());
        Assert.AreEqual("CatalogType", context.Model.FindEntityType(typeof(CatalogType))?.GetTableName());
    }

    private sealed class SqliteCatalogDbContextFixture : IDisposable
    {
        private readonly SqliteConnection _connection;

        public SqliteCatalogDbContextFixture()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
        }

        public CatalogDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<CatalogDbContext>()
                .UseSqlite(_connection)
                .Options;
            var context = new CatalogDbContext(options);
            context.Database.EnsureCreated();
            CatalogSequenceValueSourceRegistry.Set(context, new InMemorySequenceValueSource());
            return context;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }

        private sealed class InMemorySequenceValueSource : ICatalogSequenceValueSource
        {
            private readonly Dictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

            public int GetNext(DatabaseFacade database, string sequenceName)
            {
                lock (_values)
                {
                    if (_values.TryGetValue(sequenceName, out var current))
                    {
                        current++;
                        _values[sequenceName] = current;
                        return current;
                    }

                    _values[sequenceName] = 1;
                    return 1;
                }
            }

            public Task<int> GetNextAsync(DatabaseFacade database, string sequenceName, CancellationToken cancellationToken = default) =>
                Task.FromResult(GetNext(database, sequenceName));
        }
    }
}