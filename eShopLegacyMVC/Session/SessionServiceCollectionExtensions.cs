using System;
using eShopLegacy.Utilities.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace eShopLegacyMVC.Session;

public static class SessionServiceCollectionExtensions
{
    public static IServiceCollection AddSqlServerSessionModule(this IServiceCollection services, Action<SqlServerSessionOptions> configure)
    {
        _ = services ?? throw new ArgumentNullException(nameof(services));
        _ = configure ?? throw new ArgumentNullException(nameof(configure));

        var configured = new SqlServerSessionOptions();
        configure(configured);

        if (configured.IdleTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "Session idle timeout must be positive.");
        }
        if (string.IsNullOrWhiteSpace(configured.CookieName))
        {
            throw new ArgumentException("Session cookie name is required.", nameof(configure));
        }
        configured.Cache.DefaultSlidingExpiration = configured.IdleTimeout;
        configured.Cache.Validate();

        services.AddHttpContextAccessor();
        services.AddOptions<SqlServerSessionOptions>().Configure(options =>
        {
            options.Cache.ConnectionString = configured.Cache.ConnectionString;
            options.Cache.SchemaName = configured.Cache.SchemaName;
            options.Cache.TableName = configured.Cache.TableName;
            options.Cache.DefaultSlidingExpiration = configured.Cache.DefaultSlidingExpiration;
            options.Cache.ExpiredItemsDeletionInterval = configured.Cache.ExpiredItemsDeletionInterval;
            options.CookieName = configured.CookieName;
            options.CookieHttpOnly = configured.CookieHttpOnly;
            options.CookieSecurePolicy = configured.CookieSecurePolicy;
            options.SameSite = configured.SameSite;
            options.IdleTimeout = configured.IdleTimeout;
        });

        services.AddDistributedSqlServerCache(SqlServerCacheRegistration.BuildOptions(configured.Cache));

        services.AddSession(options =>
        {
            options.Cookie.Name = configured.CookieName;
            options.Cookie.HttpOnly = configured.CookieHttpOnly;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite = configured.SameSite;
            options.Cookie.SecurePolicy = configured.CookieSecurePolicy;
            options.IdleTimeout = configured.IdleTimeout;
            options.IOTimeout = TimeSpan.FromSeconds(30);
        });

        services.TryAddSingleton<IMachineNameProvider, MachineNameProvider>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ISessionStateManager, SessionStateManager>();

        return services;
    }
}
