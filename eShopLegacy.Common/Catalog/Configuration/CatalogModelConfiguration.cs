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
            .IsRequired();
        entity.Ignore(ci => ci.PictureUri);
        entity.HasRequired(ci => ci.CatalogBrand)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogBrandId);
        entity.HasRequired(ci => ci.CatalogType)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogTypeId);
    }
}
#else
using eShopLegacyMVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace eShopLegacy.Catalog.Configuration;

public static class CatalogModelConfiguration
{
    public static void Configure(ModelBuilder builder)
    {
        ConfigureCatalogType(builder.Entity<CatalogType>());
        ConfigureCatalogBrand(builder.Entity<CatalogBrand>());
        ConfigureCatalogItem(builder.Entity<CatalogItem>());
    }

    private static void ConfigureCatalogType(EntityTypeBuilder<CatalogType> entity)
    {
        entity.ToTable("CatalogType");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id).ValueGeneratedNever();
        entity.Property(cb => cb.Type)
            .IsRequired()
            .HasMaxLength(100);
    }

    private static void ConfigureCatalogBrand(EntityTypeBuilder<CatalogBrand> entity)
    {
        entity.ToTable("CatalogBrand");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id).ValueGeneratedNever();
        entity.Property(cb => cb.Brand)
            .IsRequired()
            .HasMaxLength(100);
    }

    private static void ConfigureCatalogItem(EntityTypeBuilder<CatalogItem> entity)
    {
        entity.ToTable("Catalog");
        entity.HasKey(ci => ci.Id);
        entity.Property(ci => ci.Id)
            .UseHiLo(CatalogSequenceNames.CatalogItems, schema: "dbo")
            .ValueGeneratedOnAdd();
        entity.Property(ci => ci.Name)
            .IsRequired()
            .HasMaxLength(50);
        entity.Property(ci => ci.Price)
            .IsRequired()
            .HasPrecision(18, 2);
        entity.Property(ci => ci.PictureFileName)
            .IsRequired();
        entity.Ignore(ci => ci.PictureUri);
        entity.Property(ci => ci.CatalogBrandId).IsRequired();
        entity.Property(ci => ci.CatalogTypeId).IsRequired();
        entity.HasOne(ci => ci.CatalogBrand)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogBrandId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(ci => ci.CatalogType)
            .WithMany()
            .HasForeignKey(ci => ci.CatalogTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
#endif
