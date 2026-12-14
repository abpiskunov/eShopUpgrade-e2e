using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using eShopLegacy.Common.Messaging;
using eShopLegacy.Utilities.Messaging;
using eShopLegacyMVC.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

[TestClass]
[TestCategory("Integration")]
public sealed class ServiceBusIntegrationTests
{
    [TestMethod]
    public async Task CatalogItemPublisher_SendsAndReceivesMessage()
    {
        var settings = IntegrationTestEnvironment.RequireServiceBus();
        var options = new CatalogItemQueueOptions
        {
            ConnectionString = settings.ConnectionString,
            QueueName = settings.QueueName
        };

        await using var client = new ServiceBusClient(settings.ConnectionString);
        await using var receiver = client.CreateReceiver(settings.QueueName, new ServiceBusReceiverOptions
        {
            ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete
        });

        await DrainQueueAsync(receiver);

#if NET472
        using var publisher = new ServiceBusCatalogItemQueuePublisher(options);
#else
        await using var publisher = new ServiceBusCatalogItemQueuePublisher(options);
#endif
        var item = new CatalogItem
        {
            Id = new Random().Next(1, int.MaxValue),
            Name = $"integration-item-{Guid.NewGuid():N}",
            Description = "integration test"
        };

        await publisher.PublishAsync(item, CancellationToken.None);

        var received = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(15));
        Assert.IsNotNull(received, "Expected to receive the sent catalog item.");
        Assert.AreEqual(item.Id, received.ApplicationProperties["catalogItemId"]);
        Assert.AreEqual(CatalogItemQueueOptions.DefaultSubject, received.Subject);

        using var document = JsonDocument.Parse(received.Body);
        Assert.AreEqual(item.Id, document.RootElement.GetProperty("Id").GetInt32());
        Assert.AreEqual(item.Name, document.RootElement.GetProperty("Name").GetString());
    }

    private static async Task DrainQueueAsync(ServiceBusReceiver receiver)
    {
        while (true)
        {
            var message = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(1));
            if (message == null)
            {
                break;
            }
        }
    }
}
