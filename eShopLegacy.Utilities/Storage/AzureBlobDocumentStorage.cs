using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;

namespace eShopLegacy.Utilities.Storage
{
    public sealed class AzureBlobDocumentStorage : IDocumentStorage
    {
        private readonly IBlobContainer _container;

        public AzureBlobDocumentStorage(DocumentBlobStorageOptions options)
            : this(options, new AzureBlobContainer(options))
        {
        }

        internal AzureBlobDocumentStorage(DocumentBlobStorageOptions options, IBlobContainer container)
        {
            _ = options ?? throw new ArgumentNullException(nameof(options));
            options.Validate();
            _container = container ?? throw new ArgumentNullException(nameof(container));
        }

        public async Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default)
        {
            await _container.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
            return await _container.ListAsync(cancellationToken).ConfigureAwait(false);
        }

        public async Task UploadAsync(IEnumerable<NamedStreamUpload> files, CancellationToken cancellationToken = default)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            await _container.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

            foreach (var file in files)
            {
                if (file == null)
                {
                    continue;
                }

                var normalizedName = FileNameNormalizer.Normalize(file.FileName);
                await _container.UploadAsync(normalizedName, file.ContentType, file.Content, cancellationToken).ConfigureAwait(false);
            }
        }

        public async Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default)
        {
            var normalizedName = FileNameNormalizer.Normalize(fileName);
            await _container.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
            return await _container.DownloadAsync(normalizedName, cancellationToken).ConfigureAwait(false);
        }
    }
}
