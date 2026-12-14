#if NETFRAMEWORK
#nullable enable
using System;

namespace eShopLegacy.Utilities
{
    internal static class WebHelperTestHooks
    {
        public static IDisposable OverrideFrameworkUserAgent(Func<string?> resolver) =>
            WebHelperDefaults.OverrideFrameworkUserAgent(resolver);
    }
}
#endif
