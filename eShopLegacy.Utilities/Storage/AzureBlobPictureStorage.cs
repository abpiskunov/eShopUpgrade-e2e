using System;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;

namespace eShopLegacy.Utilities.Storage
{
    public sealed class AzureBlobPictureStorage : IPictureStorage
    {
        private readonly IBlobContainer _container;

        public AzureBlobPictureStorage(PictureBlobStorageOptions options)
            : this(options, new AzureBlobContainer(options))
        {
        }

        internal AzureBlobPictureStorage(PictureBlobStorageOptions options, IBlobContainer container)
        {
            _ = options ?? throw new ArgumentNullException(nameof(options));
            options.Validate();
            _container = container ?? throw new ArgumentNullException(nameof(container));
        }

        public async Task UploadAsync(NamedStreamUpload picture, CancellationToken cancellationToken = default)
        {
            if (picture == null)
            {
                throw new ArgumentNullException(nameof(picture));
            }

            var normalized = FileNameNormalizer.Normalize(picture.FileName);
            await _container.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
            await _container.UploadAsync(normalized, picture.ContentType, picture.Content, cancellationToken).ConfigureAwait(false);
        }

        public async Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default)
        {
            var normalized = FileNameNormalizer.Normalize(fileName);
            await _container.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
            return await _container.DownloadAsync(normalized, cancellationToken).ConfigureAwait(false);
        }
    }
}
