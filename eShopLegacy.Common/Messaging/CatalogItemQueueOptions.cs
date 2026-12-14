using System;

namespace eShopLegacy.Common.Messaging
{
    public sealed class CatalogItemQueueOptions
    {
        public const string DefaultSubject = "New catalog item";

        public string ConnectionString { get; set; } = string.Empty;

        public string QueueName { get; set; } = string.Empty;

        public string Subject { get; set; } = DefaultSubject;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                throw new InvalidOperationException("Service Bus connection string is required.");
            }

            if (string.IsNullOrWhiteSpace(QueueName))
            {
                throw new InvalidOperationException("Queue name is required.");
            }

            if (string.IsNullOrWhiteSpace(Subject))
            {
                Subject = DefaultSubject;
            }
        }
    }
}
