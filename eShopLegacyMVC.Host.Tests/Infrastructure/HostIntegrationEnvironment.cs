using System;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class HostIntegrationEnvironment
{
    internal static ServiceBusSettings RequireServiceBus()
    {
        var connectionString = Require("ESHOP_SERVICEBUS_CONNECTION_STRING");
        var queueName = Require("ESHOP_SERVICEBUS_QUEUE_NAME");
        var queueOwner = Require("ESHOP_SERVICEBUS_QUEUE_OWNER");
        var lease = HostTestResourceLease.Require();
        if (!string.Equals(queueOwner, lease, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("ESHOP_SERVICEBUS_QUEUE_OWNER must match ESHOP_TEST_RESOURCE_LEASE for host regressions.");
        }

        return new ServiceBusSettings(connectionString, queueName, lease);
    }

    private static string Require(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Set the {name} environment variable before running host regressions.");
        }

        return value.Trim();
    }

    internal readonly struct ServiceBusSettings
    {
        internal ServiceBusSettings(string connectionString, string queueName, string leaseId)
        {
            ConnectionString = connectionString;
            QueueName = queueName;
            LeaseId = leaseId;
        }

        public string ConnectionString { get; }

        public string QueueName { get; }

        public string LeaseId { get; }
    }
}
