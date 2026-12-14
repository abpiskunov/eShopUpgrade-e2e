#nullable enable
using System;
using System.Threading;

namespace eShopLegacy.Utilities
{
    public static class WebHelper
    {
        private static readonly AsyncLocal<string?> CurrentRequestUserAgent = new();
        private static IUserAgentAccessor _userAgentAccessor = WebHelperDefaults.CreateDefaultAccessor();

        public static string? UserAgent
        {
            get
            {
                var overrideValue = CurrentRequestUserAgent.Value;
                if (overrideValue != null)
                {
                    return overrideValue;
                }

                return _userAgentAccessor.GetUserAgent();
            }
        }

        public static void SetCurrentRequestUserAgent(string? userAgent)
        {
            CurrentRequestUserAgent.Value = userAgent;
        }

        public static void ConfigureUserAgentAccessor(IUserAgentAccessor accessor)
        {
            _userAgentAccessor = accessor ?? throw new ArgumentNullException(nameof(accessor));
        }
    }

    public interface IUserAgentAccessor
    {
        string? GetUserAgent();
    }
}