using System.Threading;
using System.Threading.Tasks;
using eShopLegacyMVC.Models;

namespace eShopLegacy.Common.Messaging
{
    public interface ICatalogItemQueuePublisher
    {
        Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default);
    }
}
