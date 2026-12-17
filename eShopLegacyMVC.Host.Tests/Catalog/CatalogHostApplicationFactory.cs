using System;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class CatalogHostApplicationFactory : HostApplicationFactoryBase
{
    private readonly Action<CatalogModuleOptions>? _configureModule;
    private readonly Action<IServiceCollection>? _configureServices;

    public CatalogHostApplicationFactory(
        Action<CatalogModuleOptions>? configureModule = null,
        Action<IServiceCollection>? configureServices = null)
    {
        _configureModule = configureModule;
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
            configuration.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            services.AddControllersWithViews()
                    .AddApplicationPart(typeof(CatalogController).Assembly);

            services.AddCatalogModule(options =>
            {
                options.UseMockData = true;
                _configureModule?.Invoke(options);
            });

            ConfigureHostTestServices(services);
            _configureServices?.Invoke(services);
        });
    }
}
