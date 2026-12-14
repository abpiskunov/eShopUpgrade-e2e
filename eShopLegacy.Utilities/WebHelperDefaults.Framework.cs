#if NETFRAMEWORK
#nullable enable
using System;
using System.Web;

namespace eShopLegacy.Utilities
{
    internal static class WebHelperDefaults
    {
        private static Func<string?>? _override;

        public static string? GetFrameworkUserAgent()
        {
            if (_override is Func<string?> resolver)
            {
                return resolver();
            }

            return HttpContext.Current?.Request?.UserAgent;
        }

        internal static IDisposable OverrideFrameworkUserAgent(Func<string?> resolver)
        {
            if (resolver == null)
            {
                throw new ArgumentNullException(nameof(resolver));
            }

            var previous = _override;
            _override = resolver;
            return new Reset(previous);
        }

        private sealed class Reset : IDisposable
        {
            private readonly Func<string?>? _previous;

            public Reset(Func<string?>? previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                _override = _previous;
            }
        }
    }
}
#endif
