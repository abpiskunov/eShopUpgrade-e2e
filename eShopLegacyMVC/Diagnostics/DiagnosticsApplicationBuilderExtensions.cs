using Microsoft.AspNetCore.Builder;

namespace eShopLegacyMVC.Diagnostics;

internal static class DiagnosticsApplicationBuilderExtensions
{
    public static IApplicationBuilder UseDiagnosticsFailureProbe(this IApplicationBuilder app)
    {
        return app.UseMiddleware<DiagnosticsFailureProbeMiddleware>();
    }
}
