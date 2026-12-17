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
    public async Task SqlServerCache_SlidingExpirationExpiresWithoutRefresh()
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
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10)
        };

        var key = $"{settings.ResourceLease}:integration:cache:{Guid.NewGuid():N}";
        var cache = SqlServerCacheRegistration.CreateCache(options);
        try
        {
            await cache.SetAsync(key, Encoding.UTF8.GetBytes("value"), entryOptions);
            var firstRead = await cache.GetStringAsync(key);
            Assert.AreEqual("value", firstRead);

            await Task.Delay(TimeSpan.FromSeconds(3));
            var expired = await cache.GetStringAsync(key);
            Assert.IsNull(expired, "Sliding expiration should evict entries that are not refreshed before the window elapses.");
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

    [TestMethod]
    public async Task SqlServerCache_AbsoluteExpirationOverridesRefreshes()
    {
        var settings = IntegrationTestEnvironment.RequireSqlCache();
        var options = new SqlServerCacheOptions
        {
            ConnectionString = settings.ConnectionString,
            SchemaName = settings.Schema,
            TableName = settings.Table,
            DefaultSlidingExpiration = TimeSpan.FromSeconds(10)
        };

        var entryOptions = new DistributedCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromSeconds(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(4)
        };

        var key = $"{settings.ResourceLease}:integration:cache:{Guid.NewGuid():N}";
        var cache = SqlServerCacheRegistration.CreateCache(options);
        try
        {
            await cache.SetAsync(key, Encoding.UTF8.GetBytes("value"), entryOptions);
            await Task.Delay(TimeSpan.FromSeconds(1));
            await cache.RefreshAsync(key);
            await Task.Delay(TimeSpan.FromSeconds(1));
            var refreshed = await cache.GetStringAsync(key);
            Assert.AreEqual("value", refreshed, "Entry should still be present after refresh inside sliding window.");

            await Task.Delay(TimeSpan.FromSeconds(3));
            var expired = await cache.GetStringAsync(key);
            Assert.IsNull(expired, "Absolute expiration should evict entries even when continuously refreshed.");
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
