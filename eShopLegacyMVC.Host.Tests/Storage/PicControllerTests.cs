using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Storage;

[TestClass]
public class PicControllerTests
{
    [TestMethod]
    public void DefaultPictures_AreAvailableForBlobTransfer()
    {
        for (var index = 1; index <= 12; index++)
        {
            Assert.IsTrue(new FileInfo(GetDefaultPicturePath($"{index}.png")).Length > 0);
        }

        Assert.IsTrue(new FileInfo(GetDefaultPicturePath("dummy.png")).Length > 0);
    }

    [TestMethod]
    public async Task PicRoute_ReturnsStoredBytesForCatalogItem()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var expectedBytes = await SeedDefaultPictureAsync(factory, "1.png");

        var response = await client.GetAsync("/items/1/pic");

        response.EnsureSuccessStatusCode();
        Assert.AreEqual("image/png", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        CollectionAssert.AreEqual(expectedBytes, bytes);
    }

    [TestMethod]
    public async Task PicRoute_ReturnsNotFoundWhenCatalogItemMissing()
    {
        using var factory = new StorageHostApplicationFactory(services =>
        {
            services.AddSingleton<ICatalogService, EmptyCatalogService>();
        });

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/items/999/pic");
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task PicRoute_ReturnsNotFoundWhenBlobMissing()
    {
        using var factory = new StorageHostApplicationFactory(services =>
        {
            services.AddSingleton<ICatalogService>(new SingleItemCatalogService(new CatalogItem
            {
                Id = 42,
                PictureFileName = "missing.png"
            }));
        });

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/items/42/pic");
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task PicRoute_InvalidIdReturnsBadRequest()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/items/0/pic");
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<byte[]> SeedDefaultPictureAsync(StorageHostApplicationFactory factory, string fileName)
    {
        var absolutePath = GetDefaultPicturePath(fileName);

        Assert.IsTrue(File.Exists(absolutePath), $"Expected legacy picture at {absolutePath}.");

        var bytes = await File.ReadAllBytesAsync(absolutePath);
        await using var stream = new MemoryStream(bytes);
        await factory.Environment.UploadPictureAsync(fileName, "image/png", stream);
        return bytes;
    }

    private static string GetDefaultPicturePath(string fileName)
    {
        var basePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        return Path.Combine(basePath, "eShopLegacyMVC", "Setup", "Pics", fileName);
    }

    private sealed class EmptyCatalogService : ICatalogService
    {
        public void Dispose()
        {
        }

        public CatalogItem? FindCatalogItem(int id) => null;

        public IEnumerable<CatalogBrand> GetCatalogBrands() => Array.Empty<CatalogBrand>();

        public IEnumerable<CatalogType> GetCatalogTypes() => Array.Empty<CatalogType>();

        public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex) =>
            new(pageIndex, pageSize, 0, Array.Empty<CatalogItem>());

        public void CreateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

        public void UpdateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

        public void RemoveCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();
    }

    private sealed class SingleItemCatalogService : ICatalogService
    {
        private readonly CatalogItem _item;

        public SingleItemCatalogService(CatalogItem item) => _item = item;

        public void Dispose()
        {
        }

        public CatalogItem? FindCatalogItem(int id) => id == _item.Id ? _item : null;

        public IEnumerable<CatalogBrand> GetCatalogBrands() => Array.Empty<CatalogBrand>();

        public IEnumerable<CatalogType> GetCatalogTypes() => Array.Empty<CatalogType>();

        public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex) =>
            new(pageIndex, pageSize, 1, new[] { _item });

        public void CreateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

        public void UpdateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

        public void RemoveCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();
    }
}
