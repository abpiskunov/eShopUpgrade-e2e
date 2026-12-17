using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Net.Http.Headers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace eShopLegacyMVC.Test.Controllers;

[TestClass]
public sealed class DocumentsControllerTests
{
    [TestMethod]
    public async Task Index_ReturnsDocumentsAndTempDataMessageAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        storage.Setup(s => s.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { "invoice.pdf", "manual.docx" });
        var controller = CreateController(storage);
        controller.TempData["DocumentsUploadSuccess"] = "uploaded";

        var result = await controller.Index(CancellationToken.None) as ViewResult;

        Assert.IsNotNull(result);
        var model = result.Model as IReadOnlyList<string>;
        Assert.IsNotNull(model);
        CollectionAssert.AreEqual(new[] { "invoice.pdf", "manual.docx" }, model.ToList());
        Assert.AreEqual("uploaded", result.ViewData["UploadSuccess"]);
    }

    [TestMethod]
    public async Task Download_WithoutFilename_ReturnsBadRequestAsync()
    {
        var controller = CreateController(new Mock<IDocumentStorage>(MockBehavior.Strict));

        var result = await controller.Download(null, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
    }

    [TestMethod]
    public async Task Download_ReturnsFileWithNoCacheHeadersAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        var content = Encoding.UTF8.GetBytes("document");
        var download = new StoredFileDownload("report.txt", "text/plain", new MemoryStream(content), ownsStream: false);
        storage
            .Setup(s => s.DownloadAsync("report.txt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(download);
        var controller = CreateController(storage);

        var result = await controller.Download("report.txt", CancellationToken.None) as FileStreamResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("text/plain", result.ContentType);
        Assert.AreEqual("report.txt", result.FileDownloadName);
        Assert.AreEqual("no-cache", controller.Response.Headers[HeaderNames.Pragma]);
        var cacheControl = controller.Response.GetTypedHeaders().CacheControl;
        Assert.IsNotNull(cacheControl);
        Assert.IsTrue(cacheControl.NoStore);
        Assert.AreEqual("document", await ReadAsStringAsync(result.FileStream));
    }

    [TestMethod]
    public async Task Download_ReturnsNotFoundWhenBlobMissingAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        storage
            .Setup(s => s.DownloadAsync("missing.txt", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileNotFoundException());
        var controller = CreateController(storage);

        var result = await controller.Download("missing.txt", CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(NotFoundResult));
    }

    [TestMethod]
    public async Task Download_ReturnsBadRequestOnRejectedDownloadAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        storage
            .Setup(s => s.DownloadAsync("blocked.txt", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("blocked"));
        var controller = CreateController(storage);

        var result = await controller.Download("blocked.txt", CancellationToken.None) as BadRequestObjectResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("blocked", result.Value);
    }

    [TestMethod]
    public async Task Upload_RejectsEmptySelectionAsync()
    {
        var controller = CreateController(new Mock<IDocumentStorage>(MockBehavior.Strict));

        var result = await controller.Upload(new List<IFormFile>(), CancellationToken.None) as ViewResult;

        Assert.IsNotNull(result);
        Assert.IsFalse(controller.ModelState.IsValid);
        var validationEntry = controller.ModelState[string.Empty];
        Assert.IsNotNull(validationEntry);
        Assert.IsTrue(validationEntry.Errors.Count > 0);
    }

    [TestMethod]
    public async Task Upload_StreamsFilesToStorageAndRedirectsAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        List<UploadSnapshot>? capturedUploads = null;
        storage
            .Setup(s => s.UploadAsync(It.IsAny<IEnumerable<NamedStreamUpload>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<IEnumerable<NamedStreamUpload>, CancellationToken>((uploads, _) =>
            {
                capturedUploads = uploads?.Select(CaptureUpload).ToList();
            });
        var controller = CreateController(storage);
        var files = new List<IFormFile>
        {
            CreateFormFile("invoices/2024/q4.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", new byte[] { 0x01, 0x02 }),
            CreateFormFile("manual.pdf", "application/pdf", new byte[] { 0x03 })
        };

        var result = await controller.Upload(files, CancellationToken.None) as RedirectToActionResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(nameof(DocumentsController.Index), result.ActionName);
        Assert.AreEqual("2 document(s) uploaded.", controller.TempData["DocumentsUploadSuccess"]);
        Assert.IsNotNull(capturedUploads);
        var uploads = capturedUploads!;
        Assert.AreEqual(2, uploads.Count);
        Assert.AreEqual("invoices/2024/q4.xlsx", uploads[0].FileName);
        Assert.AreEqual("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", uploads[0].ContentType);
        Assert.AreEqual("manual.pdf", uploads[1].FileName);
        Assert.AreEqual(0x03, uploads[1].Content[0]);
    }

    [TestMethod]
    public async Task Upload_WhenStorageRejects_AddsModelErrorAsync()
    {
        var storage = new Mock<IDocumentStorage>(MockBehavior.Strict);
        storage
            .Setup(s => s.UploadAsync(It.IsAny<IEnumerable<NamedStreamUpload>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("invalid file"));
        var controller = CreateController(storage);
        var files = new List<IFormFile> { CreateFormFile("bad.txt", "text/plain", new byte[] { 0x01 }) };

        var result = await controller.Upload(files, CancellationToken.None) as ViewResult;

        Assert.IsNotNull(result);
        Assert.IsFalse(controller.ModelState.IsValid);
        var uploadEntry = controller.ModelState[string.Empty];
        Assert.IsNotNull(uploadEntry);
        Assert.AreEqual("invalid file", uploadEntry.Errors.Single().ErrorMessage);
    }

    private static DocumentsController CreateController(Mock<IDocumentStorage> storage)
    {
        var httpContext = new DefaultHttpContext();
        var controller = new DocumentsController(storage.Object, NullLogger<DocumentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>())
        };
        return controller;
    }

    private static IFormFile CreateFormFile(string fileName, string contentType, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "files", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private static UploadSnapshot CaptureUpload(NamedStreamUpload upload)
    {
        using var buffer = new MemoryStream();
        upload.Content.CopyTo(buffer);
        return new UploadSnapshot(upload.FileName, upload.ContentType, buffer.ToArray());
    }

    private sealed record UploadSnapshot(string FileName, string ContentType, byte[] Content);

    private static async Task<string> ReadAsStringAsync(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var text = await reader.ReadToEndAsync().ConfigureAwait(false);
        stream.Position = 0;
        return text;
    }
}
