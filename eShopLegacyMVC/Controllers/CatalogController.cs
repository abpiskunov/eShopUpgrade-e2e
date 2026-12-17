#nullable enable
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Logging;

namespace eShopLegacyMVC.Controllers;

[Route("catalog")]
public sealed class CatalogController : Controller
{
    private const string PublishFailureTempDataKey = "CatalogPublishError";

    private readonly ICatalogService _service;
    private readonly ICatalogItemQueuePublisher _queuePublisher;
    private readonly ICatalogItemPictureUriBuilder _pictureUriBuilder;
    private readonly ILogger<CatalogController> _logger;

    public CatalogController(
        ICatalogService service,
        ICatalogItemQueuePublisher queuePublisher,
        ICatalogItemPictureUriBuilder pictureUriBuilder,
        ILogger<CatalogController> logger)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _queuePublisher = queuePublisher ?? throw new ArgumentNullException(nameof(queuePublisher));
        _pictureUriBuilder = pictureUriBuilder ?? throw new ArgumentNullException(nameof(pictureUriBuilder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("")]
    [HttpGet("index")]
    public IActionResult Index(int pageSize = 10, int pageIndex = 0)
    {
        _logger.LogInformation("Loading catalog index page {PageIndex} with size {PageSize}.", pageIndex, pageSize);
        var paginatedItems = _service.GetCatalogItemsPaginated(pageSize, pageIndex);
        ApplyPictureUris(paginatedItems.Data);
        return View(paginatedItems);
    }

    [HttpGet("details/{id:int?}")]
    public IActionResult Details(int? id)
    {
        _logger.LogInformation("Loading catalog details for item {CatalogItemId}.", id);
        if (!id.HasValue)
        {
            return BadRequest();
        }

        var catalogItem = _service.FindCatalogItem(id.Value);
        if (catalogItem == null)
        {
            return NotFound();
        }

        ApplyPictureUri(catalogItem);
        ViewBag.PublishError = TempData[PublishFailureTempDataKey];
        return View(catalogItem);
    }

    [HttpGet("create")]
    public IActionResult Create()
    {
        _logger.LogInformation("Loading catalog create page.");
        PopulateSelections();
        return View(new CatalogItem());
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Id,Name,Description,Price,PictureFileName,CatalogTypeId,CatalogBrandId,AvailableStock,RestockThreshold,MaxStockThreshold,OnReorder")]
        CatalogItem? catalogItem,
        CancellationToken cancellationToken)
    {
        if (catalogItem is null)
        {
            _logger.LogWarning("Catalog item payload was null.");
            return BadRequest();
        }

        var item = catalogItem;
        _logger.LogInformation("Creating catalog item {CatalogItemName}.", item.Name);
        if (!ModelState.IsValid)
        {
            PopulateSelections(item);
            return View(item);
        }

        _service.CreateCatalogItem(item);
        ApplyPictureUri(item);

        try
        {
            await _queuePublisher.PublishAsync(item, cancellationToken).ConfigureAwait(false);
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saved catalog item {CatalogItemId} but failed to publish.", item.Id);
            TempData[PublishFailureTempDataKey] = "The catalog item was saved but could not be published. Please retry from the item details page.";
            return RedirectToAction(nameof(Details), new { id = item.Id });
        }
    }

    [HttpGet("edit/{id:int?}")]
    public IActionResult Edit(int? id)
    {
        _logger.LogInformation("Loading catalog edit page for item {CatalogItemId}.", id);
        if (!id.HasValue)
        {
            return BadRequest();
        }

        var catalogItem = _service.FindCatalogItem(id.Value);
        if (catalogItem == null)
        {
            return NotFound();
        }

        ApplyPictureUri(catalogItem);
        PopulateSelections(catalogItem);
        return View(catalogItem);
    }

    [HttpPost("edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(
        int id,
        [Bind("Id,Name,Description,Price,PictureFileName,CatalogTypeId,CatalogBrandId,AvailableStock,RestockThreshold,MaxStockThreshold,OnReorder")]
        CatalogItem? catalogItem)
    {
        if (catalogItem is null)
        {
            _logger.LogWarning("Catalog item payload was null when editing {CatalogItemId}.", id);
            return BadRequest();
        }

        var item = catalogItem;
        if (id != item.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            PopulateSelections(item);
            return View(item);
        }

        _service.UpdateCatalogItem(item);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("delete/{id:int?}")]
    public IActionResult Delete(int? id)
    {
        _logger.LogInformation("Loading catalog delete page for item {CatalogItemId}.", id);
        if (!id.HasValue)
        {
            return BadRequest();
        }

        var catalogItem = _service.FindCatalogItem(id.Value);
        if (catalogItem == null)
        {
            return NotFound();
        }

        ApplyPictureUri(catalogItem);
        return View(catalogItem);
    }

    [HttpPost("delete/{id:int}")]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(int id)
    {
        _logger.LogInformation("Deleting catalog item {CatalogItemId}.", id);
        var catalogItem = _service.FindCatalogItem(id);
        if (catalogItem == null)
        {
            return NotFound();
        }

        _service.RemoveCatalogItem(catalogItem);
        return RedirectToAction(nameof(Index));
    }

    private void PopulateSelections(CatalogItem? catalogItem = null)
    {
        ViewBag.CatalogBrandId = new SelectList(
            _service.GetCatalogBrands(),
            "Id",
            "Brand",
            catalogItem?.CatalogBrandId);
        ViewBag.CatalogTypeId = new SelectList(
            _service.GetCatalogTypes(),
            "Id",
            "Type",
            catalogItem?.CatalogTypeId);
    }

    private void ApplyPictureUris(IEnumerable<CatalogItem> items)
    {
        foreach (var item in items)
        {
            ApplyPictureUri(item);
        }
    }

    private void ApplyPictureUri(CatalogItem item)
    {
        item.PictureUri = _pictureUriBuilder.Build(HttpContext, item.Id);
    }
}
