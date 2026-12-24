using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Storage.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static eShopLegacyMVC.Host.Tests.Storage.DocumentTestClient;

namespace eShopLegacyMVC.Host.Tests.Storage;

[TestClass]
[TestCategory("Integration")]
public sealed class AzureBlobStorageHostTests
{
    [TestMethod]
    public async Task DocumentsEndpoints_WorkAgainstRealAzureBlobStorage()
    {
        using var factory = CreateFactoryOrSkip();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var first = new TestFile("files", @"c:\temp\azure-second.txt", "text/plain", "first");
        var second = new TestFile("files", "/var/tmp/azure-first.txt", "text/plain", "second");

        await UploadDocumentsAsync(client, first, second);
        var overwrite = new TestFile("files", "azure-second.txt", "text/plain", "final");
        await UploadDocumentsAsync(client, overwrite);

        var listResponse = await client.GetAsync("/documents");
        listResponse.EnsureSuccessStatusCode();

        var names = ExtractDocumentNames(await listResponse.Content.ReadAsStringAsync());
        CollectionAssert.AreEqual(new[] { "azure-first.txt", "azure-second.txt" }, names.ToArray());

        var download = await client.GetAsync("/documents/download?filename=azure-second.txt");
        download.EnsureSuccessStatusCode();
        Assert.AreEqual("final", await download.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task PicRoute_StreamsDefaultAssetFromAzureBlobStorage()
    {
        using var factory = CreateFactoryOrSkip();
        var expectedBytes = await SeedDefaultPictureAsync(factory, "1.png");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/items/1/pic");
        response.EnsureSuccessStatusCode();

        CollectionAssert.AreEqual(expectedBytes, await response.Content.ReadAsByteArrayAsync());
    }

    private static StorageHostApplicationFactory CreateFactoryOrSkip()
    {
        if (!AzureBlobStorageEnvironment.TryCreate(out var environment, out var skipReason))
        {
            Assert.Inconclusive(skipReason);
        }

        return new StorageHostApplicationFactory(environment: environment);
    }

    private static async Task<byte[]> SeedDefaultPictureAsync(StorageHostApplicationFactory factory, string fileName)
    {
        var basePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        var absolutePath = Path.Combine(basePath, "eShopLegacyMVC.Host.Tests", "TestAssets", "Pics", fileName);

        Assert.IsTrue(File.Exists(absolutePath), $"Expected legacy picture at {absolutePath}.");

        var bytes = await File.ReadAllBytesAsync(absolutePath);
        await using var stream = new MemoryStream(bytes);
        await factory.Environment.UploadPictureAsync(fileName, "image/png", stream);
        return bytes;
    }
}
