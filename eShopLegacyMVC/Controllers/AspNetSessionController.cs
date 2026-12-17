#nullable enable
using System;
using eShopLegacy.Models;
using eShopLegacyMVC.Session;
using Microsoft.AspNetCore.Mvc;

namespace eShopLegacyMVC.Controllers;

public sealed class AspNetSessionController : Controller
{
    private readonly ISessionStateManager _sessionStateManager;

    public AspNetSessionController(ISessionStateManager sessionStateManager)
    {
        _sessionStateManager = sessionStateManager ?? throw new ArgumentNullException(nameof(sessionStateManager));
    }

    [HttpGet("aspnet-session")]
    [HttpGet("AspNetSession")]
    [HttpGet("AspNetSession/Index")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var state = await _sessionStateManager.LoadAsync(HttpContext.Session, cancellationToken);
        var viewModel = SessionPageViewModel.FromState(state);
        return View(viewModel);
    }

    [HttpPost("aspnet-session")]
    [HttpPost("AspNetSession")]
    [HttpPost("AspNetSession/Index")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([Bind(Prefix = "DemoItem")] SessionDemoModel? demoItem, CancellationToken cancellationToken)
    {
        demoItem ??= new SessionDemoModel();

        if (!ModelState.IsValid)
        {
            var metadata = await _sessionStateManager.EnsureMetadataAsync(HttpContext.Session, cancellationToken);
            var invalidViewModel = new SessionPageViewModel(metadata.MachineName, metadata.SessionStartTimeUtc, demoItem);
            return View(invalidViewModel);
        }

        await _sessionStateManager.SaveDemoItemAsync(HttpContext.Session, demoItem, cancellationToken);

        var state = await _sessionStateManager.LoadAsync(HttpContext.Session, cancellationToken);
        var viewModel = SessionPageViewModel.FromState(state);
        return View(viewModel);
    }
}
