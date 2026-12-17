using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal sealed class AzureBlobStorageEnvironment : IBlobStorageTestEnvironment
{
    private readonly BlobContainerClient _documentContainerClient;
    private readonly BlobContainerClient _pictureContainerClient;

    private AzureBlobStorageEnvironment(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string is required.", nameof(connectionString));
        }

        ConnectionString = connectionString.Trim();
        DocumentContainerName = $"documents-hosttests-{Guid.NewGuid():N}";
        PictureContainerName = $"pictures-hosttests-{Guid.NewGuid():N}";

        _documentContainerClient = new BlobContainerClient(ConnectionString, DocumentContainerName);
        _pictureContainerClient = new BlobContainerClient(ConnectionString, PictureContainerName);

        Log($"Creating document container '{DocumentContainerName}'.");
        try
        {
            _documentContainerClient.CreateIfNotExists();
            Log($"Provisioned document container '{DocumentContainerName}'.");
        }
        catch (Exception ex)
        {
            Log($"Failed to create document container '{DocumentContainerName}': {ex.Message}");
            throw;
        }

        Log($"Creating picture container '{PictureContainerName}'.");
        try
        {
            _pictureContainerClient.CreateIfNotExists();
            Log($"Provisioned picture container '{PictureContainerName}'.");
        }
        catch (Exception ex)
        {
            Log($"Failed to create picture container '{PictureContainerName}': {ex.Message}");
            throw;
        }

        DocumentStorage = new AzureBlobDocumentStorage(new DocumentBlobStorageOptions
        {
            ConnectionString = ConnectionString,
            ContainerName = DocumentContainerName
        });

        PictureStorage = new AzureBlobPictureStorage(new PictureBlobStorageOptions
        {
            ConnectionString = ConnectionString,
            ContainerName = PictureContainerName
        });
    }

    public string ConnectionString { get; }

    public string DocumentContainerName { get; }

    public string PictureContainerName { get; }

    public IDocumentStorage DocumentStorage { get; }

    public IPictureStorage PictureStorage { get; }

    public static bool TryCreate(out AzureBlobStorageEnvironment? environment, out string? skipReason)
    {
        var connectionString = Environment.GetEnvironmentVariable("ESHOP_BLOB_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            environment = null;
            skipReason = "Set the ESHOP_BLOB_CONNECTION_STRING environment variable to run Azure Blob storage host tests.";
            return false;
        }

        environment = new AzureBlobStorageEnvironment(connectionString);
        skipReason = null;
        return true;
    }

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
        try
        {
            var docDeleted = _documentContainerClient.DeleteIfExists();
            Log($"Deleted document container '{DocumentContainerName}' (removed: {docDeleted.Value}).");
        }
        catch (Exception ex)
        {
            Log($"Failed to delete document container '{DocumentContainerName}': {ex.Message}");
        }

        try
        {
            var picDeleted = _pictureContainerClient.DeleteIfExists();
            Log($"Deleted picture container '{PictureContainerName}' (removed: {picDeleted.Value}).");
        }
        catch (Exception ex)
        {
            Log($"Failed to delete picture container '{PictureContainerName}': {ex.Message}");
        }
        GC.SuppressFinalize(this);
    }

    private static void Log(string message)
    {
        Console.WriteLine($"[AzureBlobStorageEnvironment] {message}");
    }
}
