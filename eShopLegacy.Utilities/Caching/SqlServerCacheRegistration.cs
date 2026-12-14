using System;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.SqlServer;
using Microsoft.Extensions.Options;
using LegacySqlServerCacheOptions = eShopLegacy.Common.Caching.SqlServerCacheOptions;
using MsSqlServerCacheOptions = Microsoft.Extensions.Caching.SqlServer.SqlServerCacheOptions;

namespace eShopLegacy.Utilities.Caching
{
    public static class SqlServerCacheRegistration
    {
        public static Action<MsSqlServerCacheOptions> BuildOptions(LegacySqlServerCacheOptions source)
        {
            _ = source ?? throw new ArgumentNullException(nameof(source));
            source.Validate();
            EnsureAbsoluteExpirationSupported(source);

            return options => Apply(source, options);
        }

        public static IDistributedCache CreateCache(LegacySqlServerCacheOptions source)
        {
            _ = source ?? throw new ArgumentNullException(nameof(source));
            source.Validate();
            EnsureAbsoluteExpirationSupported(source);

            var options = new MsSqlServerCacheOptions();
            Apply(source, options);
            return new SqlServerCache(Options.Create(options));
        }

        public static DistributedCacheEntryOptions CreateEntryOptions(LegacySqlServerCacheOptions source)
        {
            _ = source ?? throw new ArgumentNullException(nameof(source));
            source.Validate();

            var entryOptions = new DistributedCacheEntryOptions();

            if (source.DefaultAbsoluteExpiration.HasValue)
            {
                entryOptions.AbsoluteExpirationRelativeToNow = source.DefaultAbsoluteExpiration;
            }

            if (source.DefaultSlidingExpiration.HasValue)
            {
                entryOptions.SlidingExpiration = source.DefaultSlidingExpiration;
            }

            return entryOptions;
        }

        private static void Apply(LegacySqlServerCacheOptions source, MsSqlServerCacheOptions destination)
        {
            destination.ConnectionString = source.ConnectionString;
            destination.SchemaName = source.SchemaName;
            destination.TableName = source.TableName;

            if (source.DefaultSlidingExpiration.HasValue)
            {
                destination.DefaultSlidingExpiration = source.DefaultSlidingExpiration.Value;
            }

            if (source.ExpiredItemsDeletionInterval.HasValue)
            {
                destination.ExpiredItemsDeletionInterval = source.ExpiredItemsDeletionInterval.Value;
            }
        }

        private static void EnsureAbsoluteExpirationSupported(LegacySqlServerCacheOptions source)
        {
            if (source.DefaultAbsoluteExpiration.HasValue)
            {
                throw new NotSupportedException("SqlServerCacheOptions does not support default absolute expiration; configure per-entry expiration instead.");
            }
        }
    }
}
