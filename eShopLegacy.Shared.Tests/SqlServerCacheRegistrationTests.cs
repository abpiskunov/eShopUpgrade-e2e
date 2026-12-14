using System;
using System.Text;
using System.Threading.Tasks;
using eShopLegacy.Utilities.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using LegacySqlServerCacheOptions = eShopLegacy.Common.Caching.SqlServerCacheOptions;
using ProviderSqlServerCacheOptions = Microsoft.Extensions.Caching.SqlServer.SqlServerCacheOptions;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class SqlServerCacheRegistrationTests
    {
        [TestMethod]
        public void BuildOptions_AppliesSlidingAndDeletionIntervals()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local);Database=cache;",
                SchemaName = "dbo",
                TableName = "CacheEntries",
                DefaultSlidingExpiration = TimeSpan.FromMinutes(5),
                ExpiredItemsDeletionInterval = TimeSpan.FromMinutes(2)
            };

            var configure = SqlServerCacheRegistration.BuildOptions(options);
            var destination = new ProviderSqlServerCacheOptions();

            configure(destination);

            Assert.AreEqual(options.ConnectionString, destination.ConnectionString);
            Assert.AreEqual(options.SchemaName, destination.SchemaName);
            Assert.AreEqual(options.TableName, destination.TableName);
            Assert.AreEqual(TimeSpan.FromMinutes(5), destination.DefaultSlidingExpiration);
            Assert.AreEqual(TimeSpan.FromMinutes(2), destination.ExpiredItemsDeletionInterval);
        }

        [TestMethod]
        public void BuildOptions_ThrowsWhenAbsoluteExpirationRequested()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local);Database=cache;",
                DefaultAbsoluteExpiration = TimeSpan.FromMinutes(10)
            };

            Assert.ThrowsException<NotSupportedException>(() => SqlServerCacheRegistration.BuildOptions(options));
        }

        [TestMethod]
        public void CreateEntryOptions_ProducesAbsoluteAndSlidingDurations()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local); Database=cache;",
                DefaultSlidingExpiration = TimeSpan.FromMinutes(15),
                DefaultAbsoluteExpiration = TimeSpan.FromHours(2)
            };

            var entryOptions = SqlServerCacheRegistration.CreateEntryOptions(options);

            Assert.AreEqual(TimeSpan.FromMinutes(15), entryOptions.SlidingExpiration);
            Assert.AreEqual(TimeSpan.FromHours(2), entryOptions.AbsoluteExpirationRelativeToNow);
        }

        [TestMethod]
        public async Task CreateEntryOptions_DriveEntryExpiryWithMemoryCache()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local); Database=cache;",
                DefaultSlidingExpiration = TimeSpan.FromMilliseconds(250),
                DefaultAbsoluteExpiration = TimeSpan.FromMilliseconds(800)
            };

            var entryOptions = SqlServerCacheRegistration.CreateEntryOptions(options);
            var cache = CreateMemoryCache();
            var key = $"test:{Guid.NewGuid():N}";
            var payload = Encoding.UTF8.GetBytes("value");

            await cache.SetAsync(key, payload, entryOptions);
            var firstRead = await cache.GetStringAsync(key);
            Assert.AreEqual("value", firstRead);

            await Task.Delay(200);
            await cache.RefreshAsync(key);
            await Task.Delay(200);
            var refreshedRead = await cache.GetStringAsync(key);
            Assert.AreEqual("value", refreshedRead);

            await Task.Delay(500);
            var expiredRead = await cache.GetStringAsync(key);
            Assert.IsNull(expiredRead);
        }

        [TestMethod]
        public async Task CreateEntryOptions_EnforcesSlidingExpirationWithoutRefresh()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local); Database=cache;",
                DefaultSlidingExpiration = TimeSpan.FromMilliseconds(200),
                DefaultAbsoluteExpiration = TimeSpan.FromSeconds(2)
            };

            var entryOptions = SqlServerCacheRegistration.CreateEntryOptions(options);
            var cache = CreateMemoryCache();
            var key = $"sliding:{Guid.NewGuid():N}";

            await cache.SetStringAsync(key, "value", entryOptions);
            await Task.Delay(350);
            var expired = await cache.GetStringAsync(key);
            Assert.IsNull(expired, "Sliding expiration should remove entries that are not refreshed.");
        }

        [TestMethod]
        public async Task CreateEntryOptions_AbsoluteExpirationCapsRefreshedEntries()
        {
            var options = new LegacySqlServerCacheOptions
            {
                ConnectionString = "Server=(local); Database=cache;",
                DefaultSlidingExpiration = TimeSpan.FromSeconds(5),
                DefaultAbsoluteExpiration = TimeSpan.FromSeconds(2)
            };

            var entryOptions = SqlServerCacheRegistration.CreateEntryOptions(options);
            var cache = CreateMemoryCache();
            var key = $"absolute:{Guid.NewGuid():N}";

            await cache.SetStringAsync(key, "value", entryOptions);
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            await cache.RefreshAsync(key);
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            var refreshed = await cache.GetStringAsync(key);
            Assert.AreEqual("value", refreshed, "Refresh inside the sliding window should keep the entry alive before absolute expiry.");

            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            var expired = await cache.GetStringAsync(key);
            Assert.IsNull(expired, "Absolute expiration should evict regardless of refresh calls.");
        }

        private static IDistributedCache CreateMemoryCache()
        {
            var options = Options.Create(new MemoryDistributedCacheOptions());
            return new MemoryDistributedCache(options);
        }
    }
}
