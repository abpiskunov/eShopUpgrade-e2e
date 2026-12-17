using System;
using System.IO;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;
using Azure.Storage.Blobs;
using Azure.Storage;
using System.Text;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal sealed class TestBlobStorageEnvironment : IDisposable
{
    private const string FakeAccountKey = "C2lYjVYgZXcvbUQyYXBZc0Fna3VZd0p0T1VhRzZyWnY1Qmc1V1Y4dw==";

    private readonly InMemoryBlobTransport _transport = new();
    private readonly string _accountName = $"eshophost{Guid.NewGuid():N}";

    public TestBlobStorageEnvironment()
    {
        DocumentContainerName = $"documents-{Guid.NewGuid():N}";
        PictureContainerName = $"pictures-{Guid.NewGuid():N}";
        ConnectionString = BuildConnectionString(_accountName);

        DocumentStorage = CreateDocumentStorage(DocumentContainerName);
        PictureStorage = CreatePictureStorage(PictureContainerName);
    }

    public string ConnectionString { get; }

    public string DocumentContainerName { get; }

    public string PictureContainerName { get; }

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

    private IDocumentStorage CreateDocumentStorage(string containerName)
    {
        var options = new DocumentBlobStorageOptions
        {
            ConnectionString = ConnectionString,
            ContainerName = containerName
        };

        var containerClient = CreateContainerClient(containerName);
        var blobContainer = new AzureBlobContainer(containerClient);
        return new AzureBlobDocumentStorage(options, blobContainer);
    }

    private IPictureStorage CreatePictureStorage(string containerName)
    {
        var options = new PictureBlobStorageOptions
        {
            ConnectionString = ConnectionString,
            ContainerName = containerName
        };

        var containerClient = CreateContainerClient(containerName);
        var blobContainer = new AzureBlobContainer(containerClient);
        return new AzureBlobPictureStorage(options, blobContainer);
    }

    private BlobContainerClient CreateContainerClient(string containerName)
    {
        var blobUri = new Uri($"https://{_accountName}.blob.core.windows.net/{containerName}");
        var credential = new StorageSharedKeyCredential(_accountName, FakeAccountKey);
        var options = new BlobClientOptions
        {
            Transport = _transport
        };

        return new BlobContainerClient(blobUri, credential, options);
    }

    private static string BuildConnectionString(string accountName) =>
        $"DefaultEndpointsProtocol=https;AccountName={accountName};AccountKey={FakeAccountKey};BlobEndpoint=https://{accountName}.blob.core.windows.net/";
}
