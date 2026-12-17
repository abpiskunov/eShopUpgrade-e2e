using System;
using System.IO;
using System.Text;
using Azure;
using Azure.Storage.Blobs;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal sealed class TestBlobStorageEnvironment : IBlobStorageTestEnvironment
{
    private const string AccountName = "devstoreaccount1";
    private readonly InMemoryBlobServer _server = new(AccountName);
    private readonly string _connectionString;

    public TestBlobStorageEnvironment()
    {
        DocumentContainerName = $"documents-{Guid.NewGuid():N}";
        PictureContainerName = $"pictures-{Guid.NewGuid():N}";

        _server.EnsureContainerExists(DocumentContainerName);
        _server.EnsureContainerExists(PictureContainerName);

        _connectionString = BuildConnectionString();
        DocumentStorage = CreateDocumentStorage(DocumentContainerName, _connectionString);
        PictureStorage = CreatePictureStorage(PictureContainerName, _connectionString);
    }

    public string DocumentContainerName { get; }

    public string PictureContainerName { get; }

    public IDocumentStorage DocumentStorage { get; }

    public IPictureStorage PictureStorage { get; }

    public string ConnectionString => _connectionString;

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
        _server.Dispose();
        GC.SuppressFinalize(this);
    }

    private IDocumentStorage CreateDocumentStorage(string containerName, string connectionString)
    {
        var options = new DocumentBlobStorageOptions
        {
            ConnectionString = connectionString,
            ContainerName = containerName
        };

        var containerClient = CreateContainerClient(containerName);
        containerClient.CreateIfNotExists();
        var blobContainer = new AzureBlobContainer(containerClient);
        return new AzureBlobDocumentStorage(options, blobContainer);
    }

    private IPictureStorage CreatePictureStorage(string containerName, string connectionString)
    {
        var options = new PictureBlobStorageOptions
        {
            ConnectionString = connectionString,
            ContainerName = containerName
        };

        var containerClient = CreateContainerClient(containerName);
        containerClient.CreateIfNotExists();
        var blobContainer = new AzureBlobContainer(containerClient);
        return new AzureBlobPictureStorage(options, blobContainer);
    }

    private BlobContainerClient CreateContainerClient(string containerName)
    {
        var builder = new UriBuilder(_server.BlobEndpoint)
        {
            Path = $"{AccountName}/{containerName}".TrimStart('/')
        };

        var credential = new AzureSasCredential(_server.SasToken);
        return new BlobContainerClient(builder.Uri, credential);
    }

    private string BuildConnectionString()
    {
        var builder = new UriBuilder(_server.BlobEndpoint)
        {
            Path = AccountName
        };

        var sasToken = _server.SasToken.StartsWith("?", StringComparison.Ordinal)
            ? _server.SasToken
            : $"?{_server.SasToken}";

        return $"BlobEndpoint={builder.Uri};SharedAccessSignature={sasToken};AccountName={AccountName}";
    }
}
