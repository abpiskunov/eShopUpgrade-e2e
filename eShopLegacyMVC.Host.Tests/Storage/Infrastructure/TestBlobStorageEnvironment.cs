using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal sealed class TestBlobStorageEnvironment : IDisposable
{
    private readonly InMemoryBlobContainer _documentContainer = new();
    private readonly InMemoryBlobContainer _pictureContainer = new();

    public TestBlobStorageEnvironment()
    {
        var documentOptions = new DocumentBlobStorageOptions
        {
            ConnectionString = "UseDevelopmentStorage=true",
            ContainerName = $"documents-{Guid.NewGuid():N}"
        };

        var pictureOptions = new PictureBlobStorageOptions
        {
            ConnectionString = "UseDevelopmentStorage=true",
            ContainerName = $"pictures-{Guid.NewGuid():N}"
        };

        DocumentStorage = new AzureBlobDocumentStorage(documentOptions, _documentContainer);
        PictureStorage = new AzureBlobPictureStorage(pictureOptions, _pictureContainer);
    }

    public IDocumentStorage DocumentStorage { get; }

    public IPictureStorage PictureStorage { get; }

    public Task UploadDocumentAsync(string fileName, string contentType, string content)
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        return DocumentStorage.UploadAsync(new[] { new NamedStreamUpload(fileName, contentType, stream, stream.Length) });
    }

    public Task UploadPictureAsync(string fileName, string contentType, Stream content)
    {
        var buffer = new MemoryStream();
        content.CopyTo(buffer);
        buffer.Position = 0;
        return PictureStorage.UploadAsync(new NamedStreamUpload(fileName, contentType, buffer, buffer.Length));
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
