using System.Threading;
using System.Threading.Tasks;

namespace eShopLegacy.Common.Storage
{
    public interface IPictureStorage
    {
        Task UploadAsync(NamedStreamUpload picture, CancellationToken cancellationToken = default);

        Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default);
    }
}
