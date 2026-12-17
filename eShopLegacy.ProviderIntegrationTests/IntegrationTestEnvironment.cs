using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

internal static class IntegrationTestEnvironment
{
    internal static ServiceBusSettings RequireServiceBus()
    {
        var connectionString = Require("ESHOP_SERVICEBUS_CONNECTION_STRING");
        var queueName = Require("ESHOP_SERVICEBUS_QUEUE_NAME");
        var queueOwner = Require("ESHOP_SERVICEBUS_QUEUE_OWNER");
        var resourceLease = RequireResourceLease();
        if (!string.Equals(queueOwner, resourceLease, StringComparison.Ordinal))
        {
            throw new AssertFailedException("ESHOP_SERVICEBUS_QUEUE_OWNER must match ESHOP_TEST_RESOURCE_LEASE to confirm exclusive queue ownership.");
        }

        return new ServiceBusSettings(connectionString, queueName, resourceLease);
    }

    internal static BlobSettings RequireBlob()
    {
        var connectionString = Require("ESHOP_BLOB_CONNECTION_STRING");
        var documentContainer = Require("ESHOP_BLOB_DOCUMENT_CONTAINER");
        var pictureContainer = Require("ESHOP_BLOB_PICTURE_CONTAINER");
        var resourceLease = RequireResourceLease();
        return new BlobSettings(connectionString, documentContainer, pictureContainer, resourceLease);
    }

    internal static SqlCacheSettings RequireSqlCache()
    {
        var connectionString = Require("ESHOP_SQLCACHE_CONNECTION_STRING");
        var schema = Require("ESHOP_SQLCACHE_SCHEMA");
        var table = Require("ESHOP_SQLCACHE_TABLE");
        var resourceLease = RequireResourceLease();
        return new SqlCacheSettings(connectionString, schema, table, resourceLease);
    }

    private static string Require(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new AssertFailedException($"Set the {name} environment variable to run integration checks.");
        }

        return value;
    }

    private static string RequireResourceLease() => TestResourceLease.RequireId();

    internal readonly struct ServiceBusSettings
    {
        public ServiceBusSettings(string connectionString, string queueName, string resourceLease)
        {
            ConnectionString = connectionString;
            QueueName = queueName;
            ResourceLease = resourceLease;
        }

        public string ConnectionString { get; }

        public string QueueName { get; }

        public string ResourceLease { get; }
    }

    internal readonly struct BlobSettings
    {
        public BlobSettings(string connectionString, string documentContainer, string pictureContainer, string resourceLease)
        {
            ConnectionString = connectionString;
            DocumentContainer = documentContainer;
            PictureContainer = pictureContainer;
            ResourceLease = resourceLease;
        }

        public string ConnectionString { get; }

        public string DocumentContainer { get; }

        public string PictureContainer { get; }

        public string ResourceLease { get; }
    }

    internal readonly struct SqlCacheSettings
    {
        public SqlCacheSettings(string connectionString, string schema, string table, string resourceLease)
        {
            ConnectionString = connectionString;
            Schema = schema;
            Table = table;
            ResourceLease = resourceLease;
        }

        public string ConnectionString { get; }

        public string Schema { get; }

        public string Table { get; }

        public string ResourceLease { get; }
    }
}
