using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class HostIntegrationEnvironment
{
    internal static ServiceBusSettings RequireServiceBus()
    {
        var connectionString = Require("ESHOP_SERVICEBUS_CONNECTION_STRING");
        var queueName = Require("ESHOP_SERVICEBUS_QUEUE_NAME");
        var queueOwner = Require("ESHOP_SERVICEBUS_QUEUE_OWNER");
        var lease = HostTestResourceLease.Require();
        EnsureLeaseMatchesOwner(queueOwner, lease);

        return new ServiceBusSettings(connectionString, queueName, lease);
    }

    private static string Require(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            Assert.Inconclusive($"Set the {name} environment variable before running host regressions.");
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

    private static void EnsureLeaseMatchesOwner(string owner, string lease)
    {
        var normalizedOwner = owner?.Trim();
        var normalizedLease = lease?.Trim();
        if (string.IsNullOrEmpty(normalizedOwner) || string.IsNullOrEmpty(normalizedLease))
        {
            Assert.Inconclusive("Both ESHOP_SERVICEBUS_QUEUE_OWNER and ESHOP_TEST_RESOURCE_LEASE must be provided.");
            return;
        }

        if (!Regex.IsMatch(normalizedOwner, "^[a-zA-Z0-9_-]+$"))
        {
            throw new AssertFailedException("ESHOP_SERVICEBUS_QUEUE_OWNER must contain only letters, numbers, '-' or '_'.");
        }

        var expectedPrefix = normalizedOwner.EndsWith("-", StringComparison.Ordinal)
            ? normalizedOwner
            : normalizedOwner + "-";

        if (!normalizedLease.StartsWith(expectedPrefix, StringComparison.Ordinal))
        {
            Assert.Inconclusive($"ESHOP_TEST_RESOURCE_LEASE must begin with '{expectedPrefix}' so queue ownership cannot be spoofed.");
            return;
        }
    }
}
