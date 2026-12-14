using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Models;

namespace eShopLegacy.Utilities.Messaging
{
    public sealed class ServiceBusCatalogItemQueuePublisher : ICatalogItemQueuePublisher, IDisposable
#if !NET472
        , IAsyncDisposable
#endif
    {
        private readonly IServiceBusMessageSender _sender;
        private readonly string _subject;
        private readonly Serializing _serializer;

        public ServiceBusCatalogItemQueuePublisher(CatalogItemQueueOptions options)
            : this(options, new ServiceBusSenderAdapter(options))
        {
        }

        internal ServiceBusCatalogItemQueuePublisher(CatalogItemQueueOptions options, IServiceBusMessageSender sender, Serializing serializer = null)
        {
            _ = options ?? throw new ArgumentNullException(nameof(options));
            _ = sender ?? throw new ArgumentNullException(nameof(sender));

            options.Validate();

            _sender = sender;
            _subject = string.IsNullOrWhiteSpace(options.Subject) ? CatalogItemQueueOptions.DefaultSubject : options.Subject.Trim();
            _serializer = serializer ?? new Serializing();
        }

        public async Task PublishAsync(CatalogItem catalogItem, CancellationToken cancellationToken = default)
        {
            if (catalogItem == null)
            {
                throw new ArgumentNullException(nameof(catalogItem));
            }

            using var stream = _serializer.SerializeJson(catalogItem);
            stream.Seek(0, SeekOrigin.Begin);

            var message = new ServiceBusMessage(BinaryData.FromStream(stream))
            {
                Subject = _subject,
                ContentType = "application/json"
            };

            message.ApplicationProperties["catalogItemId"] = catalogItem.Id;

            await _sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }

        public void Dispose()
        {
            _sender.Dispose();
        }

#if !NET472
        public ValueTask DisposeAsync()
        {
            return _sender.DisposeAsync();
        }
#endif
    }
}
