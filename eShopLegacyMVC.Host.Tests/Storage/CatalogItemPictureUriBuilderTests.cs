using eShopLegacyMVC.Catalog;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Storage;

[TestClass]
public class CatalogItemPictureUriBuilderTests
{
    [TestMethod]
    public void Build_UsesNamedRouteWhenAvailable()
    {
        var httpContext = new DefaultHttpContext();
        var generator = new TestLinkGenerator { NextUri = "https://localhost/items/3/pic" };
        var builder = new CatalogItemPictureUriBuilder(generator);

        var uri = builder.Build(httpContext, 3);

        Assert.AreEqual("https://localhost/items/3/pic", uri);
        Assert.AreEqual(CatalogPictureRouteNames.GetPicRouteTemplate, generator.LastEndpointName);
    }

    [TestMethod]
    public void Build_FallsBackToManualUriWhenRouteMissing()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("example.com", 5005);

        var generator = new TestLinkGenerator();
        var builder = new CatalogItemPictureUriBuilder(generator);

        var uri = builder.Build(httpContext, 9);

        Assert.AreEqual("https://example.com:5005/items/9/pic", uri);
    }

    private sealed class TestLinkGenerator : LinkGenerator
    {
        public string? NextUri { get; set; }

        public string? LastEndpointName { get; private set; }

        public override string? GetPathByAddress<TAddress>(HttpContext httpContext, TAddress address, RouteValueDictionary values, RouteValueDictionary? ambientValues, PathString? pathBase, FragmentString fragment, LinkOptions? options)
        {
            LastEndpointName = ExtractEndpointName(address);
            return NextUri;
        }

        public override string? GetPathByAddress<TAddress>(TAddress address, RouteValueDictionary values, PathString pathBase, FragmentString fragment, LinkOptions? options)
        {
            LastEndpointName = ExtractEndpointName(address);
            return NextUri;
        }

        public override string? GetUriByAddress<TAddress>(HttpContext httpContext, TAddress address, RouteValueDictionary values, RouteValueDictionary? ambientValues, string? scheme, HostString? host, PathString? pathBase, FragmentString fragment, LinkOptions? options)
        {
            LastEndpointName = ExtractEndpointName(address);
            return NextUri;
        }

        public override string? GetUriByAddress<TAddress>(TAddress address, RouteValueDictionary values, string? scheme, HostString host, PathString pathBase, FragmentString fragment, LinkOptions? options)
        {
            LastEndpointName = ExtractEndpointName(address);
            return NextUri;
        }

        private static string? ExtractEndpointName<TAddress>(TAddress address)
        {
            if (address is null)
            {
                return null;
            }

            if (address is string name)
            {
                return name;
            }

            var type = address.GetType();
            var property = type.GetProperty("EndpointName") ?? type.GetProperty("Name");
            if (property?.PropertyType == typeof(string))
            {
                return property.GetValue(address) as string;
            }

            return null;
        }
    }
}
