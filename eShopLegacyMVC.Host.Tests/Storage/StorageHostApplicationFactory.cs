using System;
using eShopLegacyMVC.Host.Tests.Storage.Infrastructure;
using eShopLegacyMVC.Host.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Storage;

internal sealed class StorageHostApplicationFactory : HostApplicationFactoryBase
{
    private readonly Action<IServiceCollection>? _configureServices;
    private readonly IBlobStorageTestEnvironment? _providedEnvironment;

    public StorageHostApplicationFactory(
        Action<IServiceCollection>? configureServices = null,
        IBlobStorageTestEnvironment? environment = null)
    {
        _configureServices = configureServices;
        _providedEnvironment = environment;
        AutoInitializeSqlSessionInfrastructure = false;
    }

    public IBlobStorageTestEnvironment Environment
    {
        get
        {
            EnsureHostTestInfrastructure();
            return BlobStorageEnvironment;
        }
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

        builder.ConfigureServices((_, services) =>
        {
            ConfigureHostTestServices(services);
            _configureServices?.Invoke(services);
        });
    }

    protected override IBlobStorageTestEnvironment CreateBlobStorageEnvironment() =>
        _providedEnvironment ?? base.CreateBlobStorageEnvironment();

}
