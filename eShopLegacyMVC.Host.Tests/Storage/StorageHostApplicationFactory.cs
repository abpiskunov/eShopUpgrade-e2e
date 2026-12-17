using System;
using eShopLegacyMVC.Host.Tests.Storage.Infrastructure;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Host.Tests.Storage;

internal sealed class StorageHostApplicationFactory : WebApplicationFactory<Program>
{
    private readonly Action<IServiceCollection>? _configureServices;

    public StorageHostApplicationFactory(
        Action<IServiceCollection>? configureServices = null,
        IBlobStorageTestEnvironment? environment = null)
    {
        _configureServices = configureServices;
        Environment = environment ?? new TestBlobStorageEnvironment();
    }

    public IBlobStorageTestEnvironment Environment { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices((context, services) =>
        {
            services.AddSingleton(Environment);
            services.AddStorageModule(context.Configuration, options =>
            {
                options.DocumentStorageFactory = _ => Environment.DocumentStorage;
                options.PictureStorageFactory = _ => Environment.PictureStorage;
            });
            services.AddSingleton<ICatalogService, CatalogServiceMock>();

            _configureServices?.Invoke(services);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            Environment.Dispose();
        }
    }
}
