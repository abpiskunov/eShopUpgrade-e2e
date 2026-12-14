#nullable enable
namespace eShopLegacy.Utilities
{
    public static class WebHelper
    {
        public static string? UserAgent => WebHelperDefaults.GetFrameworkUserAgent();

        public static string? ResolveUserAgent(string? requestUserAgent)
        {
            if (!string.IsNullOrWhiteSpace(requestUserAgent))
            {
                return requestUserAgent;
            }

            return WebHelperDefaults.GetFrameworkUserAgent();
        }
    }
}