#if NET10_0_OR_GREATER
using eShopLegacy.Catalog.Configuration;
using eShopLegacyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace eShopLegacy.Catalog.Infrastructure;

public sealed class CatalogDbContext : DbContext
{
    public CatalogDbContext(DbContextOptions<CatalogDbContext> options)
        : base(options)
    {
    }

    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();

    public DbSet<CatalogBrand> CatalogBrands => Set<CatalogBrand>();

    public DbSet<CatalogType> CatalogTypes => Set<CatalogType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        CatalogModelConfiguration.Configure(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }
}
#endif
