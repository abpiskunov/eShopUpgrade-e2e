using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionTokens
{
    private readonly string _sessionCookieName;
    private readonly string _antiforgeryCookieName;

    public SessionTokens(string sessionCookieName, string antiforgeryCookieName)
    {
        _sessionCookieName = sessionCookieName ?? throw new ArgumentNullException(nameof(sessionCookieName));
        _antiforgeryCookieName = antiforgeryCookieName ?? throw new ArgumentNullException(nameof(antiforgeryCookieName));
    }

    public string? SessionCookie { get; private set; }

    public string? AntiforgeryCookie { get; private set; }

    public string? AntiforgeryField { get; set; }

    public void ApplyResponseHeaders(HttpResponseHeaders headers)
    {
        if (!headers.TryGetValues("Set-Cookie", out var values))
        {
            return;
        }

        foreach (var header in values)
        {
            if (header.StartsWith(_sessionCookieName, StringComparison.OrdinalIgnoreCase))
            {
                SessionCookie = header.Split(';')[0];
            }
            else if (header.StartsWith(_antiforgeryCookieName, StringComparison.OrdinalIgnoreCase))
            {
                AntiforgeryCookie = header.Split(';')[0];
            }
        }
    }

    public string BuildCookieHeader()
    {
        var cookies = new List<string>();
        if (!string.IsNullOrEmpty(SessionCookie))
        {
            cookies.Add(SessionCookie);
        }

        if (!string.IsNullOrEmpty(AntiforgeryCookie))
        {
            cookies.Add(AntiforgeryCookie);
        }

        return string.Join("; ", cookies.Where(cookie => !string.IsNullOrEmpty(cookie)));
    }

    public SessionTokens Clone()
    {
        return new SessionTokens(_sessionCookieName, _antiforgeryCookieName)
        {
            SessionCookie = SessionCookie,
            AntiforgeryCookie = AntiforgeryCookie,
            AntiforgeryField = AntiforgeryField
        };
    }
}
