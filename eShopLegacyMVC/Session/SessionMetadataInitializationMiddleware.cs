using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace eShopLegacyMVC.Session;

internal sealed class SessionMetadataInitializationMiddleware
{
    private readonly RequestDelegate _next;

    public SessionMetadataInitializationMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, ISessionStateManager sessionStateManager)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        var feature = context.Features.Get<ISessionFeature>();
        var session = feature?.Session ?? throw new InvalidOperationException(
            "Session state is not enabled. Call UseSession before UseSessionMetadataInitialization.");
        await sessionStateManager.EnsureMetadataAsync(session, context.RequestAborted).ConfigureAwait(false);

        await _next(context).ConfigureAwait(false);
    }
}
