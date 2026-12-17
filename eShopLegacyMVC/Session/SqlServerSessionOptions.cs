using System;
using eShopLegacy.Common.Caching;
using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Session;

public sealed class SqlServerSessionOptions
{
    public SqlServerSessionOptions()
    {
        Cache.DefaultSlidingExpiration = TimeSpan.FromMinutes(20);
    }

    public SqlServerCacheOptions Cache { get; } = new();

    public string CookieName { get; set; } = ".eShopLegacy.Session";

    public bool CookieHttpOnly { get; set; } = true;

    public CookieSecurePolicy CookieSecurePolicy { get; set; } = CookieSecurePolicy.Always;

    public SameSiteMode SameSite { get; set; } = SameSiteMode.Lax;

    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(20);
}
