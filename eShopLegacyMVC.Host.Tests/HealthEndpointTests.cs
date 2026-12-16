using System.Net.Http.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests;

[TestClass]
public sealed class HealthEndpointTests
{
    private static HostApplicationFactory? _factory;
    private static HttpClient? _client;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _factory = new HostApplicationFactory();
        _client = _factory.CreateClient();
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [TestMethod]
    public async Task HealthEndpoint_ReturnsHealthyStatus()
    {
        var response = await _client!.GetAsync("/health");
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<HealthResponse>();

        Assert.IsNotNull(payload);
        Assert.AreEqual("Healthy", payload!.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(payload.EnvironmentName));
        Assert.IsTrue(payload.CheckedAtUtc > DateTimeOffset.UtcNow.AddMinutes(-5));
    }

    private sealed record HealthResponse(string Status, string EnvironmentName, DateTimeOffset CheckedAtUtc);
}
