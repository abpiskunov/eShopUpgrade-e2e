using System;
using eShopLegacy.Utilities.Caching;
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
    }
}
