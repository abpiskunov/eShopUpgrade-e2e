using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace eShopLegacy.Common.Storage
{
    public interface IDocumentStorage
    {
        Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default);

        Task UploadAsync(IEnumerable<NamedStreamUpload> files, CancellationToken cancellationToken = default);

        Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default);
    }
}
