using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

internal static class IntegrationTestEnvironment
{
    internal static ServiceBusSettings RequireServiceBus()
    {
        var connectionString = Require("ESHOP_SERVICEBUS_CONNECTION_STRING");
        var queueName = Require("ESHOP_SERVICEBUS_QUEUE_NAME");
        return new ServiceBusSettings(connectionString, queueName);
    }

    internal static BlobSettings RequireBlob()
    {
        var connectionString = Require("ESHOP_BLOB_CONNECTION_STRING");
        var documentContainer = Require("ESHOP_BLOB_DOCUMENT_CONTAINER");
        var pictureContainer = Require("ESHOP_BLOB_PICTURE_CONTAINER");
        return new BlobSettings(connectionString, documentContainer, pictureContainer);
    }

    internal static SqlCacheSettings RequireSqlCache()
    {
        var connectionString = Require("ESHOP_SQLCACHE_CONNECTION_STRING");
        var schema = Require("ESHOP_SQLCACHE_SCHEMA");
        var table = Require("ESHOP_SQLCACHE_TABLE");
        return new SqlCacheSettings(connectionString, schema, table);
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

    internal readonly struct ServiceBusSettings
    {
        public ServiceBusSettings(string connectionString, string queueName)
        {
            ConnectionString = connectionString;
            QueueName = queueName;
        }

        public string ConnectionString { get; }

        public string QueueName { get; }
    }

    internal readonly struct BlobSettings
    {
        public BlobSettings(string connectionString, string documentContainer, string pictureContainer)
        {
            ConnectionString = connectionString;
            DocumentContainer = documentContainer;
            PictureContainer = pictureContainer;
        }

        public string ConnectionString { get; }

        public string DocumentContainer { get; }

        public string PictureContainer { get; }
    }

    internal readonly struct SqlCacheSettings
    {
        public SqlCacheSettings(string connectionString, string schema, string table)
        {
            ConnectionString = connectionString;
            Schema = schema;
            Table = table;
        }

        public string ConnectionString { get; }

        public string Schema { get; }

        public string Table { get; }
    }
}
