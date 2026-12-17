using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers.Api;

[Route("api")]
public sealed class CatalogController : ControllerBase
{
    [HttpGet]
    public IActionResult Index()
    {
        return new JsonResult(new { Message = "Hello World!" });
    }
}
