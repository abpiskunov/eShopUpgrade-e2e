#if !NETFRAMEWORK
#nullable enable
using System;

namespace eShopLegacy.Utilities
{
    internal static class WebHelperDefaults
    {
        public static IUserAgentAccessor CreateDefaultAccessor() => new MissingUserAgentAccessor();

        private sealed class MissingUserAgentAccessor : IUserAgentAccessor
        {
            public string? GetUserAgent()
            {
                throw new InvalidOperationException(
                    "WebHelper requires WebHelper.SetCurrentRequestUserAgent or ConfigureUserAgentAccessor when running outside System.Web.");
            }
        }
    }
}
#endif
