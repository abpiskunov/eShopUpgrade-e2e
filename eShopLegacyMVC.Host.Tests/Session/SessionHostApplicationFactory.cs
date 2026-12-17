using System;
using System.Collections.Generic;
using System.Globalization;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using eShopLegacyMVC.Session;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionHostApplicationFactory : HostApplicationFactoryBase
{
    private const string AntiforgeryCookieName = ".eshop-antiforgery";

    private readonly SqlServerSessionOptions _sessionOptions;
    private readonly string _machineName;
    private readonly string _keyRingDirectory;
    private readonly Action<IServiceCollection>? _configureServices;

    public SessionHostApplicationFactory(SqlServerSessionOptions sessionOptions, string machineName, string keyRingDirectory, Action<IServiceCollection>? configureServices = null)
    {
        _sessionOptions = sessionOptions ?? throw new ArgumentNullException(nameof(sessionOptions));
        _machineName = machineName ?? throw new ArgumentNullException(nameof(machineName));
        _keyRingDirectory = keyRingDirectory ?? throw new ArgumentNullException(nameof(keyRingDirectory));
        _configureServices = configureServices;
        AutoInitializeSqlSessionInfrastructure = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnsureHostTestInfrastructure();

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var overrides = CreateCommonConfigurationOverrides();
            overrides["Catalog:UseMockData"] = "true";
            overrides["Catalog:UseCustomizationData"] = "false";
            ApplySessionOverrides(overrides);
            configuration.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            services.AddControllersWithViews()
                    .AddApplicationPart(typeof(AspNetSessionController).Assembly);

            services.AddSqlServerSessionModule(options =>
            {
                options.Cache.ConnectionString = _sessionOptions.Cache.ConnectionString;
                options.Cache.SchemaName = _sessionOptions.Cache.SchemaName;
                options.Cache.TableName = _sessionOptions.Cache.TableName;
                options.Cache.ExpiredItemsDeletionInterval = _sessionOptions.Cache.ExpiredItemsDeletionInterval;
                options.CookieName = _sessionOptions.CookieName;
                options.CookieHttpOnly = _sessionOptions.CookieHttpOnly;
                options.CookieSecurePolicy = _sessionOptions.CookieSecurePolicy;
                options.SameSite = _sessionOptions.SameSite;
                options.IdleTimeout = _sessionOptions.IdleTimeout;
            });

            services.AddAntiforgery(options =>
            {
                options.Cookie.Name = AntiforgeryCookieName;
                options.FormFieldName = "__RequestVerificationToken";
            });

            services.AddSingleton<IMachineNameProvider>(_ => new FixedMachineNameProvider(_machineName));

            ConfigureHostTestServices(services, includeSession: false);
            _configureServices?.Invoke(services);
        });
    }

    private void ApplySessionOverrides(IDictionary<string, string?> overrides)
    {
        overrides["Session:Cache:ConnectionString"] = _sessionOptions.Cache.ConnectionString;
        overrides["Session:Cache:SchemaName"] = _sessionOptions.Cache.SchemaName;
        overrides["Session:Cache:TableName"] = _sessionOptions.Cache.TableName;
        var cleanupInterval = _sessionOptions.Cache.ExpiredItemsDeletionInterval ?? TimeSpan.FromMinutes(5);
        var cleanupSeconds = (int)Math.Max(1, cleanupInterval.TotalSeconds);
        overrides["Session:Cache:ExpiredItemsDeletionIntervalSeconds"] = cleanupSeconds.ToString(CultureInfo.InvariantCulture);

        var idleMinutes = Math.Max(1, _sessionOptions.IdleTimeout.TotalMinutes);
        overrides["Session:IdleTimeoutMinutes"] = idleMinutes.ToString(CultureInfo.InvariantCulture);
        overrides["Session:CookieName"] = _sessionOptions.CookieName;
        overrides["Session:Cookie:Name"] = _sessionOptions.CookieName;
        overrides["Session:CookieHttpOnly"] = _sessionOptions.CookieHttpOnly ? "true" : "false";
        overrides["Session:Cookie:HttpOnly"] = _sessionOptions.CookieHttpOnly ? "true" : "false";
        overrides["Session:CookieSecurePolicy"] = _sessionOptions.CookieSecurePolicy.ToString();
        overrides["Session:Cookie:SecurePolicy"] = _sessionOptions.CookieSecurePolicy.ToString();
        overrides["Session:CookieSameSite"] = _sessionOptions.SameSite.ToString();
        overrides["Session:Cookie:SameSite"] = _sessionOptions.SameSite.ToString();

        overrides["DataProtection:ApplicationName"] = "eShopLegacyMVC.SessionTests";
        overrides["DataProtection:KeyDirectory"] = _keyRingDirectory;
    }

    private sealed class FixedMachineNameProvider : IMachineNameProvider
    {
        private readonly string _name;

        public FixedMachineNameProvider(string name) => _name = name;

        public string GetMachineName() => _name;
    }

    public static string GetAntiforgeryCookieName() => AntiforgeryCookieName;
}
