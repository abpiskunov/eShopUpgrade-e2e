using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Utilities;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers.Api;

[Route("api/files")]
[Route("api/v1/files")]
public sealed class FilesController : ControllerBase
{
    private const string ContractVersion = "v1";
    private const string VersionHeaderName = "X-eShopLegacy-BrandExport-Version";

    private readonly ICatalogService _service;
    private readonly BrandExportContentBuilder _brandExportContentBuilder;

    public FilesController(
        ICatalogService service,
        BrandExportContentBuilder brandExportContentBuilder)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _brandExportContentBuilder = brandExportContentBuilder ?? throw new ArgumentNullException(nameof(brandExportContentBuilder));
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var brands = _service.GetCatalogBrands()
            .Select(b => new BrandExportModel
            {
                Id = b.Id,
                Brand = b.Brand ?? string.Empty
            })
            .ToList();

        var content = _brandExportContentBuilder.CreateContent(brands);
        var buffer = await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var contentType = content.Headers.ContentType?.ToString() ?? "application/json; charset=utf-8";
        Response.Headers[VersionHeaderName] = ContractVersion;
        return File(buffer, contentType);
    }
}
