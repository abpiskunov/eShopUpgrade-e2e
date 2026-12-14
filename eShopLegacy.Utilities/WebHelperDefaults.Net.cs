#if !NETFRAMEWORK
#nullable enable
using System;

namespace eShopLegacy.Utilities
{
    internal static class WebHelperDefaults
    {
        public static string? GetFrameworkUserAgent()
        {
            throw new InvalidOperationException(
                "WebHelper.UserAgent requires System.Web; supply a per-request value via WebHelper.ResolveUserAgent when running outside ASP.NET.");
        }
    }
}
#endif
