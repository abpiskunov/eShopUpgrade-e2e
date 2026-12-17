using System;
using System.Security.Cryptography;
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
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(30);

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
            ReceiveMode = ServiceBusReceiveMode.PeekLock
        });

#if NET472
        using var publisher = new ServiceBusCatalogItemQueuePublisher(options);
#else
        await using var publisher = new ServiceBusCatalogItemQueuePublisher(options);
#endif
        var item = new CatalogItem
        {
            Id = RandomNumberGenerator.GetInt32(1, int.MaxValue),
            Name = $"integration-item-{settings.ResourceLease}-{Guid.NewGuid():N}",
            Description = "integration test",
            PictureFileName = $"integration-{settings.ResourceLease}-{Guid.NewGuid():N}.png",
            PictureUri = $"https://contoso.example/{settings.ResourceLease}/{Guid.NewGuid():N}.png"
        };

        using var publishCts = new CancellationTokenSource(PublishTimeout);
        await publisher.PublishAsync(item, publishCts.Token);

        var received = await ReceiveForCatalogItemAsync(receiver, item.Id, publishCts.Token);
        Assert.IsNotNull(received, "Expected Service Bus to contain the published catalog item.");
        try
        {
            Assert.AreEqual(CatalogItemQueueOptions.DefaultSubject, received.Subject, "Unexpected queue subject.");

            using var document = JsonDocument.Parse(received.Body);
            Assert.AreEqual(item.Id, document.RootElement.GetProperty("Id").GetInt32());
            Assert.AreEqual(item.Name, document.RootElement.GetProperty("Name").GetString());
            Assert.AreEqual(item.Description, document.RootElement.GetProperty("Description").GetString());
            Assert.AreEqual(item.PictureFileName, document.RootElement.GetProperty("PictureFileName").GetString());
            Assert.AreEqual(item.PictureUri, document.RootElement.GetProperty("PictureUri").GetString());
        }
        finally
        {
            if (received != null)
            {
                await receiver.CompleteMessageAsync(received, publishCts.Token);
            }
        }

        await AssertNoDuplicateMessagesAsync(receiver, item.Id, publishCts.Token);
    }

    private static async Task<ServiceBusReceivedMessage> ReceiveForCatalogItemAsync(
        ServiceBusReceiver receiver,
        int catalogItemId,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + PublishTimeout;
        while (!cancellationToken.IsCancellationRequested && DateTimeOffset.UtcNow < deadline)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            var message = await receiver.ReceiveMessageAsync(
                remaining > TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : remaining,
                cancellationToken);

            if (message is null)
            {
                continue;
            }

            if (IsCatalogItemMatch(message, catalogItemId))
            {
                return message;
            }

            await receiver.AbandonMessageAsync(message, cancellationToken: cancellationToken);
        }

        Assert.Fail($"Timed out waiting for catalog item {catalogItemId} to arrive in Service Bus.");
        throw new InvalidOperationException("Unreachable");
    }

    private static async Task AssertNoDuplicateMessagesAsync(
        ServiceBusReceiver receiver,
        int catalogItemId,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
        while (!cancellationToken.IsCancellationRequested && DateTimeOffset.UtcNow < deadline)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            var duplicate = await receiver.ReceiveMessageAsync(
                remaining > TimeSpan.FromSeconds(2) ? TimeSpan.FromSeconds(2) : remaining,
                cancellationToken);

            if (duplicate is null)
            {
                continue;
            }

            if (IsCatalogItemMatch(duplicate, catalogItemId))
            {
                await receiver.AbandonMessageAsync(duplicate, cancellationToken: cancellationToken);
                Assert.Fail($"Received a second message for catalog item {catalogItemId}; expected only one publication attempt.");
            }

            await receiver.AbandonMessageAsync(duplicate, cancellationToken: cancellationToken);
        }
    }

    private static bool IsCatalogItemMatch(ServiceBusReceivedMessage message, int expectedId)
    {
        if (!message.ApplicationProperties.TryGetValue("catalogItemId", out var value))
        {
            return false;
        }

        return value switch
        {
            int intValue => intValue == expectedId,
            long longValue => longValue == expectedId,
            _ => false
        };
    }
}
