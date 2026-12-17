using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace eShopLegacyMVC.Test.Controllers;

[TestClass]
public sealed class PicControllerTests
{
    private PicController _controller = null!;
    private Mock<ICatalogService> _catalogService = null!;
    private Mock<IPictureStorage> _pictureStorage = null!;

    [TestInitialize]
    public void SetUp()
    {
        _catalogService = new Mock<ICatalogService>(MockBehavior.Strict);
        _pictureStorage = new Mock<IPictureStorage>(MockBehavior.Strict);
        _controller = new PicController(
            _catalogService.Object,
            _pictureStorage.Object,
            NullLogger<PicController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [TestMethod]
    public async Task Index_InvalidItemId_ReturnsBadRequestAsync()
    {
        var result = await _controller.Index(0, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public async Task Index_ItemMissing_ReturnsNotFoundAsync()
    {
        _catalogService.Setup(s => s.FindCatalogItem(42)).Returns((CatalogItem?)null);

        var result = await _controller.Index(42, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public async Task Index_MissingPictureFileName_ReturnsNotFoundAsync()
    {
        var item = new CatalogItem { Id = 5, PictureFileName = string.Empty };
        _catalogService.Setup(s => s.FindCatalogItem(5)).Returns(item);

        var result = await _controller.Index(5, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
        _pictureStorage.Verify(store => store.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task Index_DownloadsPictureAndInfersContentTypeAsync()
    {
        var item = new CatalogItem { Id = 7, PictureFileName = "poster.png" };
        _catalogService.Setup(s => s.FindCatalogItem(7)).Returns(item);
        var bytes = new byte[] { 0x01, 0x02, 0x03 };
        var download = new StoredFileDownload("poster.png", "application/octet-stream", new MemoryStream(bytes), ownsStream: false);
        _pictureStorage
            .Setup(store => store.DownloadAsync("poster.png", It.IsAny<CancellationToken>()))
            .ReturnsAsync(download);

        var result = await _controller.Index(7, CancellationToken.None) as FileStreamResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("image/png", result.ContentType);
        Assert.AreEqual(bytes.Length, await ReadLengthAsync(result.FileStream));
        _pictureStorage.Verify(store => store.DownloadAsync("poster.png", It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task Index_ReturnsNotFoundWhenStorageMissingAsync()
    {
        var item = new CatalogItem { Id = 3, PictureFileName = "missing.jpg" };
        _catalogService.Setup(s => s.FindCatalogItem(3)).Returns(item);
        _pictureStorage
            .Setup(store => store.DownloadAsync("missing.jpg", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileNotFoundException());

        var result = await _controller.Index(3, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    private static async Task<int> ReadLengthAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return (int)buffer.Length;
    }
}
