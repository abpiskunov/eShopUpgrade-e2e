#if NET472
using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity;
using System.Data.Entity.ModelConfiguration;
using eShopLegacyMVC.Models;

namespace eShopLegacy.Catalog.Configuration;

public static class CatalogModelConfiguration
{
    public static void Configure(DbModelBuilder builder)
    {
        ConfigureCatalogType(builder.Entity<CatalogType>());
        ConfigureCatalogBrand(builder.Entity<CatalogBrand>());
        ConfigureCatalogItem(builder.Entity<CatalogItem>());
    }

    private static void ConfigureCatalogType(EntityTypeConfiguration<CatalogType> entity)
    {
        entity.ToTable("CatalogType");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id).IsRequired();
        entity.Property(cb => cb.Type)
            .IsRequired()
            .HasMaxLength(100);
    }

    private static void ConfigureCatalogBrand(EntityTypeConfiguration<CatalogBrand> entity)
    {
        entity.ToTable("CatalogBrand");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id).IsRequired();
        entity.Property(cb => cb.Brand)
            .IsRequired()
            .HasMaxLength(100);
    }

    private static void ConfigureCatalogItem(EntityTypeConfiguration<CatalogItem> entity)
    {
        entity.ToTable("Catalog");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id)
            .HasDatabaseGeneratedOption(DatabaseGeneratedOption.None)
            .IsRequired();
        entity.Property(ci => ci.Name)
            .IsRequired()
            .HasMaxLength(50);
        entity.Property(ci => ci.Price)
            .IsRequired();
        entity.Property(ci => ci.PictureFileName)
            .IsRequired()
            .HasMaxLength(50);
        entity.Ignore(ci => ci.PictureUri);
        entity.HasRequired(ci => ci.CatalogBrand)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogBrandId);
        entity.HasRequired(ci => ci.CatalogType)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogTypeId);
    }
}
#endif
