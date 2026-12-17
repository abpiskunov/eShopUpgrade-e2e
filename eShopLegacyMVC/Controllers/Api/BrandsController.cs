using System;
using System.Collections.Generic;
using System.Linq;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers.Api;

[Route("api/brands")]
public sealed class BrandsController : ControllerBase
{
    private readonly ICatalogService _service;

    public BrandsController(ICatalogService service)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
    }

    [HttpGet]
    public ActionResult<IEnumerable<CatalogBrand>> Get()
    {
        var brands = _service.GetCatalogBrands().ToList();
        return Ok(brands);
    }

    [HttpGet("{id:int}")]
    public ActionResult<CatalogBrand> Get(int id)
    {
        var brand = _service.GetCatalogBrands().FirstOrDefault(x => x.Id == id);
        if (brand == null)
        {
            return NotFound();
        }

        return Ok(brand);
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var brand = _service.GetCatalogBrands().FirstOrDefault(x => x.Id == id);
        if (brand == null)
        {
            return NotFound();
        }

        // Demo behavior: do not delete the record; just return success.
        return Ok();
    }
}
