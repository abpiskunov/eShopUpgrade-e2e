using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

[TestClass]
[TestCategory("Integration")]
public sealed class AzureBlobIntegrationTests
{
    [TestMethod]
    public async Task DocumentStorage_RoundTripsBytesAndOverwrite()
    {
        var settings = IntegrationTestEnvironment.RequireBlob();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = cts.Token;
        var options = new DocumentBlobStorageOptions
        {
            ConnectionString = settings.ConnectionString,
            ContainerName = settings.DocumentContainer
        };

        var storage = new AzureBlobDocumentStorage(options);
        var name = $"integration-{settings.ResourceLease}-{Guid.NewGuid():N}.txt";
        var overwritePayload = "second";

        try
        {
            await storage.UploadAsync(new[]
            {
                new NamedStreamUpload($@"c:\temp\{name}", "text/plain", CreateStream("first"))
            }, token);

            await storage.UploadAsync(new[]
            {
                new NamedStreamUpload($@"/var/tmp/{name}", "text/plain", CreateStream(overwritePayload))
            }, token);

            using var download = await storage.DownloadAsync(name, token);
            using var reader = new StreamReader(download.Content, Encoding.UTF8, false, 1024, leaveOpen: false);
            Assert.AreEqual(overwritePayload, await reader.ReadToEndAsync());
            Assert.AreEqual("text/plain", download.ContentType);
        }
        finally
        {
            await DeleteBlobAsync(settings.ConnectionString, settings.DocumentContainer, name, token);
        }
    }

    [TestMethod]
    public async Task PictureStorage_UploadsAndDownloadsNormalizedNames()
    {
        var settings = IntegrationTestEnvironment.RequireBlob();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = cts.Token;
        var options = new PictureBlobStorageOptions
        {
            ConnectionString = settings.ConnectionString,
            ContainerName = settings.PictureContainer
        };

        var storage = new AzureBlobPictureStorage(options);
        var name = $"pictures/{settings.ResourceLease}-{Guid.NewGuid():N}.png";

        try
        {
            await storage.UploadAsync(new NamedStreamUpload(name, "image/png", CreateStream("image-data")), token);
            using var download = await storage.DownloadAsync(name, token);
            using var reader = new StreamReader(download.Content, Encoding.UTF8, false, 1024, leaveOpen: false);
            Assert.AreEqual("image-data", await reader.ReadToEndAsync());
        }
        finally
        {
            await DeleteBlobAsync(settings.ConnectionString, settings.PictureContainer, FileNameNormalizer.Normalize(name), token);
        }
    }

    [TestMethod]
    public async Task DocumentStorage_ListsNormalizedBasenames()
    {
        var settings = IntegrationTestEnvironment.RequireBlob();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = cts.Token;
        var options = new DocumentBlobStorageOptions
        {
            ConnectionString = settings.ConnectionString,
            ContainerName = settings.DocumentContainer
        };

        var storage = new AzureBlobDocumentStorage(options);
        var firstOriginal = $@"c:\dropbox\{settings.ResourceLease}-{Guid.NewGuid():N}.txt";
        var secondOriginal = $"nested/{settings.ResourceLease}-{Guid.NewGuid():N}.txt";
        var normalizedFirst = FileNameNormalizer.Normalize(firstOriginal);
        var normalizedSecond = FileNameNormalizer.Normalize(secondOriginal);

        try
        {
            await storage.UploadAsync(new[]
            {
                new NamedStreamUpload(firstOriginal, "text/plain", CreateStream("first")),
                new NamedStreamUpload(secondOriginal, "text/plain", CreateStream("second"))
            }, token);

            var names = await storage.ListAsync(token);
            CollectionAssert.IsSubsetOf(new[] { normalizedFirst, normalizedSecond }, names.ToArray());
        }
        finally
        {
            await DeleteBlobAsync(settings.ConnectionString, settings.DocumentContainer, normalizedFirst, token);
            await DeleteBlobAsync(settings.ConnectionString, settings.DocumentContainer, normalizedSecond, token);
        }
    }

    [TestMethod]
    public async Task DocumentStorage_DownloadMissingBlobThrows()
    {
        var settings = IntegrationTestEnvironment.RequireBlob();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = cts.Token;
        var options = new DocumentBlobStorageOptions
        {
            ConnectionString = settings.ConnectionString,
            ContainerName = settings.DocumentContainer
        };

        var storage = new AzureBlobDocumentStorage(options);
        await Assert.ThrowsExceptionAsync<FileNotFoundException>(() =>
            storage.DownloadAsync($"{settings.ResourceLease}-missing-{Guid.NewGuid():N}.txt", token));
    }

    private static MemoryStream CreateStream(string text) => new(Encoding.UTF8.GetBytes(text));

    private static async Task DeleteBlobAsync(string connectionString, string container, string name, CancellationToken token)
    {
        var client = new BlobContainerClient(connectionString, container);
        await client.DeleteBlobIfExistsAsync(name, cancellationToken: token);
    }
}
