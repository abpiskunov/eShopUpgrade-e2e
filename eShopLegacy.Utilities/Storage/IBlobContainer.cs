using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;

namespace eShopLegacy.Utilities.Storage
{
    internal interface IBlobContainer
    {
        Task EnsureCreatedAsync(CancellationToken cancellationToken);

        Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);

        Task UploadAsync(string fileName, string contentType, Stream content, CancellationToken cancellationToken);

        Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken);
    }
}
