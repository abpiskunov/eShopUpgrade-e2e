using System;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Catalog;

internal sealed class RealCatalogHostApplicationFactory : HostApplicationFactoryBase
{
    private readonly string _catalogConnectionString;
    private readonly HostIntegrationEnvironment.ServiceBusSettings _serviceBus;
    private readonly Action<CatalogItemQueueOptions>? _configureQueue;

    public RealCatalogHostApplicationFactory(
        string catalogConnectionString,
        HostIntegrationEnvironment.ServiceBusSettings serviceBus,
        Action<CatalogItemQueueOptions>? configureQueue = null)
    {
        _catalogConnectionString = catalogConnectionString;
        _serviceBus = serviceBus;
        _configureQueue = configureQueue;
        AutoInitializeSqlSessionInfrastructure = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnsureHostTestInfrastructure();
        RequireSqlSessionInfrastructure();

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var overrides = CreateCommonConfigurationOverrides();
            overrides["Catalog:UseMockData"] = "false";
            overrides["Catalog:UseCustomizationData"] = "false";
            configuration.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            services.AddControllersWithViews()
                .AddApplicationPart(typeof(CatalogController).Assembly);

            services.AddCatalogModule(options =>
            {
                options.UseMockData = false;
                options.UseCustomizationData = false;
                options.UseSqlServer(_catalogConnectionString);
                options.UsePictureSink(_ => new BlobCatalogPictureSink(BlobStorageEnvironment.PictureStorage));
                options.ConfigureQueue(queueOptions =>
                {
                    queueOptions.ConnectionString = _serviceBus.ConnectionString;
                    queueOptions.QueueName = _serviceBus.QueueName;
                    queueOptions.Subject = CatalogItemQueueOptions.DefaultSubject;
                    _configureQueue?.Invoke(queueOptions);
                });
            });

            ConfigureHostTestServices(services, includeStorage: false, includeSession: true);
        });
    }
}
