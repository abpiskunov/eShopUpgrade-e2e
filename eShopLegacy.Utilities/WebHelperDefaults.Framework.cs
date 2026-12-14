#if NETFRAMEWORK
#nullable enable
using System.Web;

namespace eShopLegacy.Utilities
{
    internal static class WebHelperDefaults
    {
        public static IUserAgentAccessor CreateDefaultAccessor() => new HttpContextUserAgentAccessor();

        private sealed class HttpContextUserAgentAccessor : IUserAgentAccessor
        {
            public string? GetUserAgent()
            {
                return HttpContext.Current?.Request?.UserAgent;
            }
        }
    }
}
#endif
