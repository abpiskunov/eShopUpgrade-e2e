using System;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class CatalogHostApplicationFactory : WebApplicationFactory<Program>
{
    private readonly Action<CatalogModuleOptions>? _configureModule;
    private readonly Action<IServiceCollection>? _configureServices;

    public CatalogHostApplicationFactory(
        Action<CatalogModuleOptions>? configureModule = null,
        Action<IServiceCollection>? configureServices = null)
    {
        _configureModule = configureModule;
        _configureServices = configureServices;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.AddControllersWithViews()
                    .AddApplicationPart(typeof(CatalogController).Assembly);

            services.AddCatalogModule(options =>
            {
                options.UseMockData = true;
                _configureModule?.Invoke(options);
            });

            _configureServices?.Invoke(services);
        });
    }
}
