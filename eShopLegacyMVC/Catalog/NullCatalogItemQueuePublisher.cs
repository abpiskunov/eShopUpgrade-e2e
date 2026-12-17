using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Models;

namespace eShopLegacyMVC.Catalog;

internal sealed class NullCatalogItemQueuePublisher : ICatalogItemQueuePublisher
{
    public Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
