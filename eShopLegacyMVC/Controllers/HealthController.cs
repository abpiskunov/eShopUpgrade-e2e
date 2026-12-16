using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

namespace eShopLegacyMVC.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    private readonly IHostEnvironment _environment;

    public HealthController(IHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet]
    public ActionResult<HealthResponse> Get()
    {
        var payload = new HealthResponse(
            Status: "Healthy",
            EnvironmentName: _environment.EnvironmentName,
            CheckedAtUtc: DateTimeOffset.UtcNow);

        return Ok(payload);
    }
}

public sealed record HealthResponse(string Status, string EnvironmentName, DateTimeOffset CheckedAtUtc);
