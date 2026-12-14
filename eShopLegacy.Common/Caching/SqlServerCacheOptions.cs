using System;

namespace eShopLegacy.Common.Caching
{
    public sealed class SqlServerCacheOptions
    {
        private const string DefaultSchemaName = "dbo";
        private const string DefaultTableName = "CacheData";

        public string ConnectionString { get; set; } = string.Empty;

        public string SchemaName { get; set; } = DefaultSchemaName;

        public string TableName { get; set; } = DefaultTableName;

        public TimeSpan? DefaultSlidingExpiration { get; set; } = TimeSpan.FromMinutes(20);

        public TimeSpan? DefaultAbsoluteExpiration { get; set; }

        public TimeSpan? ExpiredItemsDeletionInterval { get; set; } = TimeSpan.FromMinutes(5);

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                throw new InvalidOperationException("SQL cache connection string is required.");
            }

            if (string.IsNullOrWhiteSpace(SchemaName))
            {
                throw new InvalidOperationException("SQL cache schema name is required.");
            }

            if (string.IsNullOrWhiteSpace(TableName))
            {
                throw new InvalidOperationException("SQL cache table name is required.");
            }

            if (DefaultSlidingExpiration.HasValue && DefaultSlidingExpiration.Value <= TimeSpan.Zero)
            {
                throw new InvalidOperationException("Sliding expiration must be positive when specified.");
            }

            if (DefaultAbsoluteExpiration.HasValue && DefaultAbsoluteExpiration.Value <= TimeSpan.Zero)
            {
                throw new InvalidOperationException("Absolute expiration must be positive when specified.");
            }
        }
    }
}
