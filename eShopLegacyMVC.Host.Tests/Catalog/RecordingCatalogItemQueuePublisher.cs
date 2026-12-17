using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Models;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class RecordingCatalogItemQueuePublisher : ICatalogItemQueuePublisher
{
    private readonly List<CatalogItemSnapshot> _items = new();

    public IReadOnlyList<CatalogItemSnapshot> PublishedItems => _items;

    public Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default)
    {
        if (catalogItem == null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        var snapshot = new CatalogItemSnapshot(
            catalogItem.Id,
            catalogItem.Name,
            catalogItem.Description,
            catalogItem.Price,
            catalogItem.CatalogBrandId,
            catalogItem.CatalogTypeId,
            catalogItem.AvailableStock,
            catalogItem.RestockThreshold,
            catalogItem.MaxStockThreshold);

        _items.Add(snapshot);
        return Task.CompletedTask;
    }

    internal sealed record CatalogItemSnapshot(
        int Id,
        string Name,
        string Description,
        decimal Price,
        int CatalogBrandId,
        int CatalogTypeId,
        int AvailableStock,
        int RestockThreshold,
        int MaxStockThreshold);

    public CatalogItemSnapshot Single() => _items.Single();
}
