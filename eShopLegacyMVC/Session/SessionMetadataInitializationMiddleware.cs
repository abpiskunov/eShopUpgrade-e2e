using System;
using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Session;

internal sealed class SessionMetadataInitializationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ISessionStateManager _sessionStateManager;

    public SessionMetadataInitializationMiddleware(RequestDelegate next, ISessionStateManager sessionStateManager)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _sessionStateManager = sessionStateManager ?? throw new ArgumentNullException(nameof(sessionStateManager));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        var feature = context.Features.Get<ISessionFeature>();
        if (feature?.Session is { } session)
        {
            await _sessionStateManager.EnsureMetadataAsync(session, context.RequestAborted).ConfigureAwait(false);
        }

        await _next(context).ConfigureAwait(false);
    }
}
