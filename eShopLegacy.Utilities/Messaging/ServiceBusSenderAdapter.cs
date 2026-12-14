using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using eShopLegacy.Common.Messaging;

namespace eShopLegacy.Utilities.Messaging
{
    internal interface IServiceBusMessageSender : IDisposable
#if !NET472
        , IAsyncDisposable
#endif
    {
        Task SendAsync(ServiceBusMessage message, CancellationToken cancellationToken);
    }

    internal sealed class ServiceBusSenderAdapter : IServiceBusMessageSender
    {
        private readonly ServiceBusClient _client;
        private readonly ServiceBusSender _sender;

        public ServiceBusSenderAdapter(CatalogItemQueueOptions options)
        {
            options.Validate();
            _client = new ServiceBusClient(options.ConnectionString);
            _sender = _client.CreateSender(options.QueueName);
        }

        public Task SendAsync(ServiceBusMessage message, CancellationToken cancellationToken)
        {
            return _sender.SendMessageAsync(message, cancellationToken);
        }

        public void Dispose()
        {
#if NET472
            _sender.CloseAsync().GetAwaiter().GetResult();
            _client.DisposeAsync().AsTask().GetAwaiter().GetResult();
#else
            _sender.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _client.DisposeAsync().AsTask().GetAwaiter().GetResult();
#endif
        }

#if !NET472
        public async ValueTask DisposeAsync()
        {
            await _sender.DisposeAsync().ConfigureAwait(false);
            await _client.DisposeAsync().ConfigureAwait(false);
        }
#endif
    }
}
