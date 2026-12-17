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
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(30);
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task CatalogItemPublisher_SendsAndReceivesMessage()
    {
        var settings = IntegrationTestEnvironment.RequireServiceBus();
        var options = new CatalogItemQueueOptions
        {
            ConnectionString = settings.ConnectionString,
            QueueName = settings.QueueName
        };
        Log($"[ProviderServiceBus] lease={settings.ResourceLease}, queue={settings.QueueName}");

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
            Id = TestRandom.NextPositiveInt(),
            Name = $"integration-item-{settings.ResourceLease}-{Guid.NewGuid():N}",
            Description = "integration test",
            PictureFileName = $"integration-{settings.ResourceLease}-{Guid.NewGuid():N}.png",
            PictureUri = $"https://contoso.example/{settings.ResourceLease}/{Guid.NewGuid():N}.png"
        };

        using var publishCts = new CancellationTokenSource(PublishTimeout);
        await publisher.PublishAsync(item, publishCts.Token);
        Log($"[ProviderServiceBusPublish] lease={settings.ResourceLease}, queue={settings.QueueName}, subject={CatalogItemQueueOptions.DefaultSubject}, catalogItemId={item.Id}, messageName={item.Name}");

        var received = await ReceiveForCatalogItemAsync(receiver, item.Id, settings.ResourceLease, publishCts.Token);
        Assert.IsNotNull(received, "Expected Service Bus to contain the published catalog item.");
        var message = received!;
        try
        {
            Assert.AreEqual(CatalogItemQueueOptions.DefaultSubject, message.Subject, "Unexpected queue subject.");

            using var document = JsonDocument.Parse(message.Body);
            Assert.AreEqual(item.Id, document.RootElement.GetProperty("Id").GetInt32());
            Assert.AreEqual(item.Name, document.RootElement.GetProperty("Name").GetString());
            Assert.AreEqual(item.Description, document.RootElement.GetProperty("Description").GetString());
            Assert.AreEqual(item.PictureFileName, document.RootElement.GetProperty("PictureFileName").GetString());
            Assert.AreEqual(item.PictureUri, document.RootElement.GetProperty("PictureUri").GetString());
            Log($"[ProviderServiceBusReceipt] lease={settings.ResourceLease}, queue={settings.QueueName}, messageId={message.MessageId}, subject={message.Subject}, contentType={message.ContentType}, catalogItemId={item.Id}");
        }
        finally
        {
            if (message != null)
            {
                try
                {
                    await receiver.CompleteMessageAsync(message, publishCts.Token);
                    Log($"[ProviderServiceBusCleanup] lease={settings.ResourceLease}, queue={settings.QueueName}, messageId={message.MessageId}, completed=True");
                }
                catch (Exception ex)
                {
                    Log($"[ProviderServiceBusCleanup] lease={settings.ResourceLease}, queue={settings.QueueName}, messageId={message.MessageId}, completed=False, error={ex.Message}");
                    throw;
                }
            }
        }
    }

    private async Task<ServiceBusReceivedMessage> ReceiveForCatalogItemAsync(
        ServiceBusReceiver receiver,
        int catalogItemId,
        string resourceLease,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + PublishTimeout;
        while (!cancellationToken.IsCancellationRequested && DateTimeOffset.UtcNow < deadline)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            var wait = remaining > TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : remaining;
            ServiceBusReceivedMessage? message = null;
            try
            {
                message = await receiver.ReceiveMessageAsync(wait, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Log($"[ProviderServiceBusReceive] lease={resourceLease}, catalogItemId={catalogItemId}, cancelled=True");
                break;
            }

            if (message is null)
            {
                continue;
            }

            if (IsCatalogItemMatch(message, catalogItemId, resourceLease))
            {
                return message;
            }

            var observedId = message.ApplicationProperties.TryGetValue("catalogItemId", out var value)
                ? value?.ToString()
                : "(missing)";
            Log($"[ProviderServiceBusReceive] lease={resourceLease}, catalogItemId={catalogItemId}, abandoningMessageId={message.MessageId}, observedCatalogItemId={observedId}");
            await receiver.AbandonMessageAsync(message, cancellationToken: cancellationToken);
        }

        Log($"[ProviderServiceBusReceive] lease={resourceLease}, catalogItemId={catalogItemId}, timedOut=True");
        Assert.Fail($"Timed out waiting for catalog item {catalogItemId} to arrive in Service Bus.");
        throw new InvalidOperationException("Unreachable");
    }
    private bool IsCatalogItemMatch(ServiceBusReceivedMessage message, int expectedId, string resourceLease)
    {
        if (!message.ApplicationProperties.TryGetValue("catalogItemId", out var value))
        {
            return false;
        }

        var matchesId = value switch
        {
            int intValue => intValue == expectedId,
            long longValue => longValue == expectedId,
            _ => false
        };

        if (!matchesId)
        {
            return false;
        }

        using var document = JsonDocument.Parse(message.Body);
        if (!document.RootElement.TryGetProperty("Name", out var nameElement))
        {
            return false;
        }

        var name = nameElement.GetString();
        return !string.IsNullOrEmpty(name) &&
               name.IndexOf(resourceLease, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void Log(string message) => TestContext?.WriteLine(message);
}
