#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.ViewModel;

namespace eShopLegacyMVC.Services;

public sealed class CatalogServiceMock : ICatalogService
{
    private readonly List<CatalogItem> _catalogItems;

    public CatalogServiceMock()
    {
        _catalogItems = CatalogSeedDefaults.GetPreconfiguredCatalogItems().ToList();
        AttachNavigationProperties(_catalogItems);
    }

    public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex)
    {
        var itemsOnPage = _catalogItems
            .OrderBy(c => c.Id)
            .Skip(pageSize * pageIndex)
            .Take(pageSize)
            .ToList();

        return new PaginatedItemsViewModel<CatalogItem>(pageIndex, pageSize, _catalogItems.Count, itemsOnPage);
    }

    public CatalogItem? FindCatalogItem(int id)
    {
        return _catalogItems.FirstOrDefault(x => x.Id == id);
    }

    public IEnumerable<CatalogType> GetCatalogTypes()
    {
        return CatalogSeedDefaults.GetPreconfiguredCatalogTypes();
    }

    public IEnumerable<CatalogBrand> GetCatalogBrands()
    {
        return CatalogSeedDefaults.GetPreconfiguredCatalogBrands();
    }

    public void CreateCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        var maxId = _catalogItems.Count == 0 ? 1 : _catalogItems.Max(i => i.Id) + 1;
        catalogItem.Id = maxId;
        _catalogItems.Add(catalogItem);
    }

    public void UpdateCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        var originalItem = FindCatalogItem(catalogItem.Id);
        if (originalItem != null)
        {
            var index = _catalogItems.IndexOf(originalItem);
            _catalogItems[index] = catalogItem;
        }
    }

    public void RemoveCatalogItem(CatalogItem catalogItem)
    {
        if (catalogItem is null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        _catalogItems.Remove(catalogItem);
    }

    public void Dispose()
    {
    }

    private static void AttachNavigationProperties(List<CatalogItem> items)
    {
        var catalogTypes = CatalogSeedDefaults.GetPreconfiguredCatalogTypes().ToList();
        var catalogBrands = CatalogSeedDefaults.GetPreconfiguredCatalogBrands().ToList();

        foreach (var item in items)
        {
            item.CatalogBrand = catalogBrands.First(b => b.Id == item.CatalogBrandId);
            item.CatalogType = catalogTypes.First(t => t.Id == item.CatalogTypeId);
        }
    }
}
