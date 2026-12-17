using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Pipeline;

[TestClass]
public sealed class PipelineRouteTests
{
    private static HostApplicationFactory? _factory;
    private static HttpClient? _client;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _factory = new HostApplicationFactory();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [TestMethod]
    public async Task RootRedirectsToCatalogIndex()
    {
        var response = await _client!.GetAsync("/");
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/catalog", response.Headers.Location?.OriginalString);
    }

    [TestMethod]
    public async Task CatalogIndexHonorsLegacyCasingRoute()
    {
        var response = await _client!.GetAsync("/Catalog/Index");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "Catalog manager");
    }

    [TestMethod]
    public async Task ErrorEndpointReturnsSharedView()
    {
        var response = await _client!.GetAsync("/error");
        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "An error occurred while processing your request.");
        StringAssert.Contains(html, "Request ID:");
    }

    [TestMethod]
    public async Task ErrorEndpointAcceptsReExecutedPosts()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/error")
        {
            Content = new StringContent(string.Empty)
        };

        var response = await _client!.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode, "POST /error should re-render the production error view.");
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "An error occurred while processing your request.");
    }
}
