using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using eShopLegacy.Common.Storage;

namespace eShopLegacy.Utilities.Storage
{
    internal sealed class AzureBlobContainer : IBlobContainer
    {
        private readonly BlobContainerClient _containerClient;
        private readonly SemaphoreSlim _creationGate = new(1, 1);
        private bool _initialized;

        public AzureBlobContainer(BlobStorageOptions options)
        {
            _ = options ?? throw new ArgumentNullException(nameof(options));
            options.Validate();
            _containerClient = new BlobContainerClient(options.ConnectionString, options.ContainerName);
        }

        public AzureBlobContainer(BlobContainerClient containerClient)
        {
            _containerClient = containerClient ?? throw new ArgumentNullException(nameof(containerClient));
        }

        public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
        {
            if (_initialized)
            {
                return;
            }

            await _creationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_initialized)
                {
                    return;
                }

                await _containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken).ConfigureAwait(false);
                _initialized = true;
            }
            finally
            {
                _creationGate.Release();
            }
        }

        public async Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
        {
            var results = new List<string>();
            await foreach (var blobItem in _containerClient.GetBlobsAsync(cancellationToken: cancellationToken))
            {
                results.Add(blobItem.Name);
            }

            return results.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public async Task UploadAsync(string fileName, string contentType, Stream content, CancellationToken cancellationToken)
        {
            var blobClient = _containerClient.GetBlobClient(fileName);
            if (content.CanSeek)
            {
                content.Seek(0, SeekOrigin.Begin);
            }

            var headers = new BlobHttpHeaders { ContentType = contentType };
            await blobClient.UploadAsync(content, new BlobUploadOptions { HttpHeaders = headers }, cancellationToken).ConfigureAwait(false);
        }

        public async Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken)
        {
            var blobClient = _containerClient.GetBlobClient(fileName);
            if (!await blobClient.ExistsAsync(cancellationToken).ConfigureAwait(false))
            {
                throw new FileNotFoundException($"Blob '{fileName}' was not found.", fileName);
            }

            var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            var result = response.Value;
            return new StoredFileDownload(fileName, result.Details.ContentType ?? "application/octet-stream", result.Content);
        }
    }
}
