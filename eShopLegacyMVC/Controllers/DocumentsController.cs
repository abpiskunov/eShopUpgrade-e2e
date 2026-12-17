using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace eShopLegacyMVC.Controllers;

#nullable enable

public sealed class DocumentsController : Controller
{
    private const string UploadSuccessKey = "DocumentsUploadSuccess";

    private readonly IDocumentStorage _documentStorage;
    private readonly ILogger<DocumentsController> _logger;

    public DocumentsController(IDocumentStorage documentStorage, ILogger<DocumentsController> logger)
    {
        _documentStorage = documentStorage ?? throw new ArgumentNullException(nameof(documentStorage));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("/documents")]
    [HttpGet("/documents/index")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var documents = await _documentStorage.ListAsync(cancellationToken);
        ViewData["UploadSuccess"] = TempData[UploadSuccessKey];
        return View(documents);
    }

    [HttpGet("/documents/download")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Download(string? filename, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            return BadRequest("Filename is required.");
        }

        try
        {
            var headers = Response.GetTypedHeaders();
            headers.CacheControl = new CacheControlHeaderValue
            {
                NoStore = true,
                NoCache = true,
                MaxAge = TimeSpan.Zero
            };
            Response.Headers[HeaderNames.Pragma] = "no-cache";

            var download = await _documentStorage.DownloadAsync(filename, cancellationToken);
            if (!TryRegisterForDispose(download))
            {
                HttpContext.Response.RegisterForDispose(download);
            }
            return File(download.Content, download.ContentType, download.FileName);
        }
        catch (FileNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Rejected document download.");
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("/documents/upload")]
    public IActionResult Upload()
    {
        return View();
    }

    [HttpPost("/documents/upload")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(List<IFormFile>? files, CancellationToken cancellationToken)
    {
        var uploads = files?
            .Where(static f => f is { Length: > 0 })
            .ToList();

        if (uploads == null || uploads.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Select at least one non-empty document.");
            return View();
        }

        var normalizedUploads = new List<NamedStreamUpload>(uploads.Count);
        var openStreams = new List<Stream>(uploads.Count);

        try
        {
            foreach (var file in uploads)
            {
                var stream = file.OpenReadStream();
                openStreams.Add(stream);

                var upload = new NamedStreamUpload(file.FileName, file.ContentType, stream, file.Length);
                normalizedUploads.Add(upload);
            }

            await _documentStorage.UploadAsync(normalizedUploads, cancellationToken);
            TempData[UploadSuccessKey] = $"{normalizedUploads.Count} document(s) uploaded.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Rejected document upload.");
            ModelState.AddModelError(string.Empty, ex.Message);
            return View();
        }
        finally
        {
            foreach (var stream in openStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    [HttpPost("/Documents/UploadDocument")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> UploadDocument(List<IFormFile>? files, CancellationToken cancellationToken) =>
        Upload(files, cancellationToken);

    private bool TryRegisterForDispose(IDisposable disposable)
    {
        var responseBodyFeature = HttpContext.Features.Get<IHttpResponseBodyFeature>();
        if (responseBodyFeature is null)
        {
            return false;
        }

        var registerMethod = responseBodyFeature
            .GetType()
            .GetMethod("RegisterForDispose", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, binder: null, types: new[] { typeof(IDisposable) }, modifiers: null);
        if (registerMethod is null)
        {
            return false;
        }

        registerMethod.Invoke(responseBodyFeature, new object[] { disposable });
        return true;
    }
}
