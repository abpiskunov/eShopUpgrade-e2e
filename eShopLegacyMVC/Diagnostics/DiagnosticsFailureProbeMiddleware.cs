using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Diagnostics;

internal sealed class DiagnosticsFailureProbeMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IOptionsMonitor<DiagnosticsFailureProbeOptions> _optionsMonitor;
    private readonly ILogger<DiagnosticsFailureProbeMiddleware> _logger;

    public DiagnosticsFailureProbeMiddleware(
        RequestDelegate next,
        IOptionsMonitor<DiagnosticsFailureProbeOptions> optionsMonitor,
        ILogger<DiagnosticsFailureProbeMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _optionsMonitor = optionsMonitor ?? throw new ArgumentNullException(nameof(optionsMonitor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var options = _optionsMonitor.CurrentValue;
        if (IsProbeRequest(context, options))
        {
            _logger.LogInformation("Diagnostics failure probe header matched on {Path}. Throwing synthetic exception.", context.Request.Path);
            throw new InvalidOperationException("Diagnostics failure probe triggered.");
        }

        await _next(context).ConfigureAwait(false);
    }

    private static bool IsProbeRequest(HttpContext context, DiagnosticsFailureProbeOptions options)
    {
        if (context is null)
        {
            return false;
        }

        if (options is null || string.IsNullOrWhiteSpace(options.SharedSecret))
        {
            return false;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            return false;
        }

        if (!context.Request.Path.Equals(options.Path, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(options.HeaderName))
        {
            return false;
        }

        if (!context.Request.Headers.TryGetValue(options.HeaderName, out var values))
        {
            return false;
        }

        return values.Any(value => string.Equals(value, options.SharedSecret, StringComparison.Ordinal));
    }
}
