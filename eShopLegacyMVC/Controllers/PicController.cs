using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace eShopLegacyMVC.Controllers;

[Route("items/{catalogItemId:int}/pic", Name = CatalogPictureRouteNames.GetPicRouteTemplate)]
public sealed class PicController : Controller
{
    private readonly ICatalogService _catalogService;
    private readonly IPictureStorage _pictureStorage;
    private readonly ILogger<PicController> _logger;

    public PicController(
        ICatalogService catalogService,
        IPictureStorage pictureStorage,
        ILogger<PicController> logger)
    {
        _catalogService = catalogService ?? throw new ArgumentNullException(nameof(catalogService));
        _pictureStorage = pictureStorage ?? throw new ArgumentNullException(nameof(pictureStorage));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    [ResponseCache(Duration = int.MaxValue, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Index(int catalogItemId, CancellationToken cancellationToken)
    {
        if (catalogItemId <= 0)
        {
            return BadRequest();
        }

        var item = _catalogService.FindCatalogItem(catalogItemId);
        if (item is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(item.PictureFileName))
        {
            _logger.LogWarning("Catalog item {CatalogItemId} has no picture file name.", catalogItemId);
            return NotFound();
        }

        try
        {
            var download = await _pictureStorage.DownloadAsync(item.PictureFileName, cancellationToken);
            HttpContext.Response.RegisterForDispose(download);
            var contentType = InferContentType(download.FileName, download.ContentType);
            return File(download.Content, contentType);
        }
        catch (FileNotFoundException ex)
        {
            _logger.LogWarning(ex, "Picture blob {PictureFileName} missing for catalog item {CatalogItemId}.", item.PictureFileName, catalogItemId);
            return NotFound();
        }
    }

    private static string InferContentType(string fileName, string storageContentType)
    {
        if (!string.IsNullOrWhiteSpace(storageContentType) && !string.Equals(storageContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            return storageContentType;
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".bmp" => "image/bmp",
            ".tiff" => "image/tiff",
            ".wmf" => "image/wmf",
            ".jp2" => "image/jp2",
            ".svg" => "image/svg+xml",
            _ => "application/octet-stream"
        };
    }
}
