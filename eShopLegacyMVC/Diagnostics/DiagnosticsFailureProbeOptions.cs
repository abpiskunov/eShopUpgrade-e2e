using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Diagnostics;

public sealed class DiagnosticsFailureProbeOptions
{
    public PathString Path { get; set; } = new("/diagnostics/post-exception");

    public string HeaderName { get; set; } = "X-eShopLegacy-Diagnostics-Fault";

    public string? SharedSecret { get; set; }
}
