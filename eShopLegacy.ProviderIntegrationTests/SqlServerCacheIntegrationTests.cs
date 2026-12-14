using System;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Common.Caching;
using eShopLegacy.Utilities.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

[TestClass]
[TestCategory("Integration")]
public sealed class SqlServerCacheIntegrationTests
{
    [TestMethod]
    public async Task SqlServerCache_PersistsRefreshesAndExpires()
    {
        var settings = IntegrationTestEnvironment.RequireSqlCache();
        var options = new SqlServerCacheOptions
        {
            ConnectionString = settings.ConnectionString,
            SchemaName = settings.Schema,
            TableName = settings.Table,
            DefaultSlidingExpiration = TimeSpan.FromSeconds(2)
        };

        var entryOptions = new DistributedCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromSeconds(2),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(6)
        };

        var key = $"integration:cache:{Guid.NewGuid():N}";
        var cache = SqlServerCacheRegistration.CreateCache(options);
        try
        {
            await cache.SetAsync(key, Encoding.UTF8.GetBytes("value"), entryOptions);
            var firstRead = await cache.GetStringAsync(key);
            Assert.AreEqual("value", firstRead);

            await Task.Delay(TimeSpan.FromSeconds(1.5));
            await cache.RefreshAsync(key);
            var refreshed = await cache.GetStringAsync(key);
            Assert.AreEqual("value", refreshed);

            await Task.Delay(TimeSpan.FromSeconds(5));
            var expired = await cache.GetStringAsync(key);
            Assert.IsNull(expired, "Cache entry should expire after the absolute window even when refreshed.");
        }
        finally
        {
            await cache.RemoveAsync(key);
            if (cache is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }
}
