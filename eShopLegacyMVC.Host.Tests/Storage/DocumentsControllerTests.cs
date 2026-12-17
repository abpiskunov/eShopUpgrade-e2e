using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Html.Parser;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Storage;

[TestClass]
public class DocumentsControllerTests
{
    [TestMethod]
    public async Task UploadAndListDocuments_ShowsNormalizedSortedFilenames()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await UploadDocumentsAsync(client,
            new TestFile("files", @"c:\temp\zeta.txt", "text/plain", "zeta-bytes"),
            new TestFile("files", "/var/tmp/alpha.txt", "text/plain", "alpha-bytes"));

        var response = await client.GetAsync("/documents");
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();
        CollectionAssert.AreEqual(new[] { "alpha.txt", "zeta.txt" }, ExtractDocumentNames(html).ToArray());
    }

    [TestMethod]
    public async Task Download_ReturnsLatestBytesWithAttachmentDisposition()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await UploadDocumentsAsync(client, new TestFile("files", @"reports\summary.txt", "text/plain", "first"));
        await UploadDocumentsAsync(client, new TestFile("files", @"reports\summary.txt", "text/plain", "second"));

        var response = await client.GetAsync("/documents/download?filename=summary.txt");
        response.EnsureSuccessStatusCode();

        Assert.IsTrue(response.Content.Headers.ContentDisposition?.ToString().Contains("filename=summary.txt"));
        var payload = await response.Content.ReadAsStringAsync();
        Assert.AreEqual("second", payload);
    }

    [TestMethod]
    public async Task Download_InvalidNameReturnsBadRequest()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/documents/download?filename=../secret.txt");

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task Download_MissingBlobReturnsNotFound()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/documents/download?filename=missing.txt");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task Download_ReturnsStoredContentType()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await UploadDocumentsAsync(client, new TestFile("files", "alpha.txt", "application/pdf", "payload"));

        var response = await client.GetAsync("/documents/download?filename=alpha.txt");
        response.EnsureSuccessStatusCode();

        Assert.AreEqual("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [TestMethod]
    public async Task Upload_InvalidPathShowsValidationMessage()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var result = await PostUploadAsync(client, expectRedirect: false,
            new TestFile("files", "../secrets.txt", "text/plain", "payload"));

        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
        var html = await result.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "Path traversal segments");
    }

    [TestMethod]
    public async Task Upload_LegacyRouteRemainsAvailable()
    {
        using var factory = new StorageHostApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await UploadDocumentsAsync(client, "/Documents/UploadDocument", new TestFile("files", "legacy.txt", "text/plain", "legacy"));

        var response = await client.GetAsync("/documents");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        CollectionAssert.Contains(ExtractDocumentNames(html).ToArray(), "legacy.txt");
    }

    [TestMethod]
    public async Task Upload_DisposesStreamsWhenCancelled()
    {
        var storage = new ThrowingDocumentStorage();
        var controller = new DocumentsController(storage, NullLogger<DocumentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var formFile = new TrackingFormFile("report.txt", "text/plain", "payload");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            controller.Upload(new List<IFormFile> { formFile }, cts.Token));

        Assert.IsTrue(formFile.StreamDisposed);
        Assert.IsTrue(storage.CapturedToken.IsCancellationRequested);
    }

    [TestMethod]
    public async Task Download_RegistersDownloadForDisposal()
    {
        var download = new StoredFileDownload("report.txt", "text/plain", new MemoryStream(Encoding.UTF8.GetBytes("payload")));
        var storage = new DownloadingDocumentStorage(download);
        var controller = new DocumentsController(storage, NullLogger<DocumentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = CreateHttpContext() }
        };

        var result = await controller.Download("report.txt", CancellationToken.None);

        Assert.IsInstanceOfType<FileStreamResult>(result);
        var feature = (TrackingResponseBodyFeature)controller.HttpContext.Features.Get<IHttpResponseBodyFeature>()!;
        Assert.IsTrue(feature.Registered.Contains(download));
        foreach (var disposable in feature.Registered)
        {
            disposable.Dispose();
        }
    }

    private static Task UploadDocumentsAsync(HttpClient client, params TestFile[] files) =>
        UploadDocumentsAsync(client, "/documents/upload", files);

    private static async Task UploadDocumentsAsync(HttpClient client, string path, params TestFile[] files)
    {
        var response = await PostUploadAsync(client, path, expectRedirect: true, files);
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostUploadAsync(HttpClient client, bool expectRedirect, params TestFile[] files) =>
        PostUploadAsync(client, "/documents/upload", expectRedirect, files);

    private static async Task<HttpResponseMessage> PostUploadAsync(HttpClient client, string path, bool expectRedirect, params TestFile[] files)
    {
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/documents/upload");
        using var form = new MultipartFormDataContent();

        foreach (var file in files)
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(file.Content));
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            form.Add(content, file.FieldName, file.FileName);
        }

        form.Add(new StringContent(token), "__RequestVerificationToken");
        var response = await client.PostAsync(path, form);
        if (expectRedirect)
        {
            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        }

        return response;
    }

    private static IReadOnlyList<string> ExtractDocumentNames(string html)
    {
        var parser = new HtmlParser();
        var document = parser.ParseDocument(html);
        return document.QuerySelectorAll("table tbody tr td:first-child")
            .Select(cell => cell.TextContent.Trim())
            .Where(name => !string.IsNullOrEmpty(name))
            .ToList();
    }

    private sealed record TestFile(string FieldName, string FileName, string ContentType, string Content);

    private sealed class ThrowingDocumentStorage : IDocumentStorage
    {
        public CancellationToken CapturedToken { get; private set; }

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task UploadAsync(IEnumerable<NamedStreamUpload> files, CancellationToken cancellationToken = default)
        {
            CapturedToken = cancellationToken;
            throw new OperationCanceledException(cancellationToken);
        }

        public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class TrackingFormFile : IFormFile
    {
        private readonly TrackingMemoryStream _stream;

        public TrackingFormFile(string fileName, string contentType, string content)
        {
            _stream = new TrackingMemoryStream(content);
            FileName = fileName;
            ContentType = contentType;
            Length = _stream.Length;
            Name = "files";
        }

        public string ContentType { get; }

        public string ContentDisposition => string.Empty;

        public IHeaderDictionary Headers { get; } = new HeaderDictionary();

        public long Length { get; }

        public string Name { get; }

        public string FileName { get; }

        public bool StreamDisposed => _stream.Disposed;

        public void CopyTo(Stream target) => _stream.CopyTo(target);

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) =>
            _stream.CopyToAsync(target, 81920, cancellationToken);

        public Stream OpenReadStream() => _stream;
    }

    private sealed class TrackingMemoryStream : MemoryStream
    {
        public TrackingMemoryStream(string content)
            : base(Encoding.UTF8.GetBytes(content))
        {
        }

        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private static DefaultHttpContext CreateHttpContext()
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseBodyFeature>(new TrackingResponseBodyFeature());
        return context;
    }

    private sealed class DownloadingDocumentStorage : IDocumentStorage
    {
        private readonly StoredFileDownload _download;

        public DownloadingDocumentStorage(StoredFileDownload download) => _download = download;

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task UploadAsync(IEnumerable<NamedStreamUpload> files, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult(_download);
    }

    private sealed class TrackingResponseBodyFeature : IHttpResponseBodyFeature
    {
        private readonly MemoryStream _stream = new();
        private readonly PipeWriter _writer;

        public TrackingResponseBodyFeature()
        {
            _writer = PipeWriter.Create(_stream, new StreamPipeWriterOptions(leaveOpen: true));
        }

        public List<IDisposable> Registered { get; } = new();

        public Stream Stream => _stream;

        public PipeWriter Writer => _writer;

        public void DisableBuffering()
        {
        }

        public Task SendFileAsync(string path, long offset, long? count, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CompleteAsync() => Task.CompletedTask;

        public void Dispose() => _stream.Dispose();

        public void RegisterForDispose(IDisposable disposable) => Registered.Add(disposable);

        public void RegisterForDisposeAsync(IAsyncDisposable disposable) =>
            Registered.Add(new AsyncDisposableWrapper(disposable));
    }

    private sealed class AsyncDisposableWrapper : IDisposable
    {
        private readonly IAsyncDisposable _inner;

        public AsyncDisposableWrapper(IAsyncDisposable inner) => _inner = inner;

        public void Dispose() => _inner.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
