using System;
using System.IO;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Session;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionHostApplicationFactory : WebApplicationFactory<Program>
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
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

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

            services.AddDataProtection()
                    .SetApplicationName("eShopLegacyMVC.SessionTests")
                    .PersistKeysToFileSystem(new DirectoryInfo(_keyRingDirectory));

            services.AddAntiforgery(options =>
            {
                options.Cookie.Name = AntiforgeryCookieName;
                options.FormFieldName = "__RequestVerificationToken";
            });

            services.AddSingleton<IMachineNameProvider>(_ => new FixedMachineNameProvider(_machineName));
            services.AddTransient<IStartupFilter>(_ => new SessionStartupFilter());

            _configureServices?.Invoke(services);
        });
    }

    private sealed class SessionStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.UseSession();
                app.UseSessionMetadataInitialization();
                next(app);
            };
        }
    }

    private sealed class FixedMachineNameProvider : IMachineNameProvider
    {
        private readonly string _name;

        public FixedMachineNameProvider(string name) => _name = name;

        public string GetMachineName() => _name;
    }

    public static string GetAntiforgeryCookieName() => AntiforgeryCookieName;
}
