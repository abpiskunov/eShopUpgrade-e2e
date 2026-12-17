#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.ViewModel;
using Microsoft.EntityFrameworkCore;

namespace eShopLegacyMVC.Services;

public sealed class CatalogService : ICatalogService
{
    private readonly CatalogDbContext _dbContext;

    public CatalogService(CatalogDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex)
    {
        if (pageSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");
        }

        if (pageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), pageIndex, "Page index cannot be negative.");
        }

        var totalItems = _dbContext.CatalogItems.LongCount();

        var itemsOnPage = _dbContext.CatalogItems
            .AsNoTracking()
            .Include(c => c.CatalogBrand)
            .Include(c => c.CatalogType)
            .OrderBy(c => c.Id)
            .Skip(pageSize * pageIndex)
            .Take(pageSize)
            .ToList();

        return new PaginatedItemsViewModel<CatalogItem>(pageIndex, pageSize, totalItems, itemsOnPage);
    }

    public CatalogItem? FindCatalogItem(int id)
    {
        return _dbContext.CatalogItems
            .AsNoTracking()
            .Include(c => c.CatalogBrand)
            .Include(c => c.CatalogType)
            .FirstOrDefault(ci => ci.Id == id);
    }

    public IEnumerable<CatalogType> GetCatalogTypes()
    {
        return _dbContext.CatalogTypes
            .AsNoTracking()
            .OrderBy(t => t.Type)
            .ToList();
    }

    public IEnumerable<CatalogBrand> GetCatalogBrands()
    {
        return _dbContext.CatalogBrands
            .AsNoTracking()
            .OrderBy(b => b.Brand)
            .ToList();
    }

    public void CreateCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        _dbContext.CatalogItems.Add(catalogItem);
        _dbContext.SaveChanges();
    }

    public void UpdateCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        _dbContext.Attach(catalogItem);
        _dbContext.Entry(catalogItem).State = EntityState.Modified;
        _dbContext.SaveChanges();
    }

    public void RemoveCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        _dbContext.Attach(catalogItem);
        _dbContext.CatalogItems.Remove(catalogItem);
        _dbContext.SaveChanges();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
