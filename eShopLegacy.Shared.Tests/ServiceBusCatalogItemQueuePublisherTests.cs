using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using eShopLegacy.Common.Messaging;
using eShopLegacy.Utilities.Messaging;
using eShopLegacyMVC.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class ServiceBusCatalogItemQueuePublisherTests
    {
        [TestMethod]
        public async Task PublishAsync_WritesSubjectBodyAndProperties()
        {
            var item = new CatalogItem { Id = 12, Name = "Test" };
            var options = new CatalogItemQueueOptions { ConnectionString = "Endpoint=sb://unit.test/;", QueueName = "catalog-items" };
            var sender = new FakeServiceBusSender();
            var publisher = new ServiceBusCatalogItemQueuePublisher(options, sender);

            await publisher.PublishAsync(item, CancellationToken.None);

            Assert.AreEqual(CatalogItemQueueOptions.DefaultSubject, sender.LastMessage.Subject);
            Assert.AreEqual("application/json", sender.LastMessage.ContentType);
            Assert.AreEqual(item.Id, sender.LastMessage.ApplicationProperties["catalogItemId"]);

            var body = JsonDocument.Parse(sender.LastMessage.Body.ToString());
            Assert.AreEqual(item.Name, body.RootElement.GetProperty("Name").GetString());
            Assert.AreEqual(item.Id, body.RootElement.GetProperty("Id").GetInt32());
        }

        [TestMethod]
        public async Task PublishAsync_PreservesCustomSubjectAndJsonId()
        {
            var item = new CatalogItem { Id = 418, Name = "Subject test" };
            var options = new CatalogItemQueueOptions { ConnectionString = "Endpoint=sb://unit.test/;", QueueName = "catalog-items", Subject = "Created" };
            var sender = new FakeServiceBusSender();
            var publisher = new ServiceBusCatalogItemQueuePublisher(options, sender);

            await publisher.PublishAsync(item, CancellationToken.None);

            Assert.AreEqual("Created", sender.LastMessage.Subject);
            var body = JsonDocument.Parse(sender.LastMessage.Body.ToString());
            Assert.AreEqual(item.Id, body.RootElement.GetProperty("Id").GetInt32());
        }

        [TestMethod]
        public async Task PublishAsync_ThrowsWhenCancelled()
        {
            var item = new CatalogItem { Id = 99, Name = "Cancelled" };
            var options = new CatalogItemQueueOptions { ConnectionString = "Endpoint=sb://unit.test/;", QueueName = "catalog-items" };
            var sender = new FakeServiceBusSender();
            var publisher = new ServiceBusCatalogItemQueuePublisher(options, sender);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => publisher.PublishAsync(item, cts.Token));
        }

        [TestMethod]
        public async Task PublishAsync_BubblesSenderFailures()
        {
            var item = new CatalogItem { Id = 21, Name = "Errors" };
            var options = new CatalogItemQueueOptions { ConnectionString = "Endpoint=sb://unit.test/;", QueueName = "catalog-items" };
            var sender = new FakeServiceBusSender
            {
                ExceptionToThrow = new InvalidOperationException("boom")
            };
            var publisher = new ServiceBusCatalogItemQueuePublisher(options, sender);

            var exception = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => publisher.PublishAsync(item, CancellationToken.None));
            Assert.AreEqual("boom", exception.Message);
        }

        private sealed class FakeServiceBusSender : IServiceBusMessageSender
        {
            public ServiceBusMessage LastMessage { get; private set; }

            public Exception ExceptionToThrow { get; set; }

            public Task SendAsync(ServiceBusMessage message, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (ExceptionToThrow != null)
                {
                    throw ExceptionToThrow;
                }

                LastMessage = message;
                return Task.CompletedTask;
            }

            public void Dispose()
            {
            }

#if !NET472
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
#endif
        }
    }
}
