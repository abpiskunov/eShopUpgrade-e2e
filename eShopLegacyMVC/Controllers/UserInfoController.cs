using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers;

[Authorize]
public sealed class UserInfoController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(User as ClaimsPrincipal ?? new ClaimsPrincipal());
    }
}
