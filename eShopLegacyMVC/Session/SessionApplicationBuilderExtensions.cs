using System;
using Microsoft.AspNetCore.Builder;

namespace eShopLegacyMVC.Session;

public static class SessionApplicationBuilderExtensions
{
    public static IApplicationBuilder UseSessionMetadataInitialization(this IApplicationBuilder builder)
    {
        _ = builder ?? throw new ArgumentNullException(nameof(builder));
        return builder.UseMiddleware<SessionMetadataInitializationMiddleware>();
    }
}
