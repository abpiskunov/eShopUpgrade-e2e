using System;

namespace eShopLegacy.Common.Storage
{
    public abstract class BlobStorageOptions
    {
        public string ConnectionString { get; set; } = string.Empty;

        public string ContainerName { get; set; } = string.Empty;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                throw new InvalidOperationException("Blob connection string is required.");
            }

            if (string.IsNullOrWhiteSpace(ContainerName))
            {
                throw new InvalidOperationException("Blob container name is required.");
            }
        }
    }
}
