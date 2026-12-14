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
            Assert.Inconclusive($"Set the {name} environment variable to run integration checks.");
        }

        return value;
    }

    internal readonly record struct ServiceBusSettings(string ConnectionString, string QueueName);

    internal readonly record struct BlobSettings(string ConnectionString, string DocumentContainer, string PictureContainer);

    internal readonly record struct SqlCacheSettings(string ConnectionString, string Schema, string Table);
}
