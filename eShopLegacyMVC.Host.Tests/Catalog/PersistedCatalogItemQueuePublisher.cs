using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class PersistedCatalogItemQueuePublisher : ICatalogItemQueuePublisher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly List<CatalogItemSnapshot> _snapshots = new();

    public PersistedCatalogItemQueuePublisher(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    public IReadOnlyList<CatalogItemSnapshot> PublishedItems => _snapshots;

    public async Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default)
    {
        if (catalogItem == null)
        {
            throw new ArgumentNullException(nameof(catalogItem));
        }

        using var scope = _scopeFactory.CreateScope();
        var catalogService = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var persisted = catalogService.FindCatalogItem(catalogItem.Id);
        if (persisted == null)
        {
            throw new InvalidOperationException($"Catalog item {catalogItem.Id} was not persisted before publish.");
        }

        var snapshot = new CatalogItemSnapshot(
            persisted.Id,
            persisted.Name,
            persisted.Description,
            persisted.Price,
            persisted.CatalogBrandId,
            persisted.CatalogTypeId,
            persisted.PictureFileName,
            persisted.AvailableStock,
            persisted.RestockThreshold,
            persisted.MaxStockThreshold,
            persisted.OnReorder);

        _snapshots.Add(snapshot);
    }

    internal sealed record CatalogItemSnapshot(
        int Id,
        string Name,
        string? Description,
        decimal Price,
        int CatalogBrandId,
        int CatalogTypeId,
        string PictureFileName,
        int AvailableStock,
        int RestockThreshold,
        int MaxStockThreshold,
        bool OnReorder);
}
