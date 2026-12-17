using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Catalog;

public interface ICatalogItemPictureUriBuilder
{
    string Build(HttpContext httpContext, int catalogItemId);
}
