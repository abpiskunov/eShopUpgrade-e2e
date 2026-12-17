using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace eShopLegacyMVC.Catalog;

public sealed class CatalogItemPictureUriBuilder : ICatalogItemPictureUriBuilder
{
    private readonly LinkGenerator _linkGenerator;

    public CatalogItemPictureUriBuilder(LinkGenerator linkGenerator)
    {
        _linkGenerator = linkGenerator ?? throw new ArgumentNullException(nameof(linkGenerator));
    }

    public string Build(HttpContext httpContext, int catalogItemId)
    {
        if (catalogItemId <= 0)
        {
            return string.Empty;
        }

        var uri = _linkGenerator.GetUriByName(httpContext, CatalogPictureRouteNames.GetPicRouteTemplate, new { catalogItemId });
        if (!string.IsNullOrEmpty(uri))
        {
            return uri;
        }

        if (httpContext == null)
        {
            return string.Empty;
        }

        var request = httpContext.Request;
        return new UriBuilder(request.Scheme, request.Host.Host, request.Host.Port ?? -1, $"items/{catalogItemId}/pic").Uri.ToString();
    }
}
