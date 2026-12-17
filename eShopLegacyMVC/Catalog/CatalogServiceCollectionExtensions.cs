using System;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
using eShopLegacy.Utilities;
using eShopLegacy.Utilities.Messaging;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class CatalogServiceCollectionExtensions
{
    public static IServiceCollection AddCatalogModule(
        this IServiceCollection services,
        Action<CatalogModuleOptions> configure)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configure == null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        var moduleOptions = new CatalogModuleOptions();
        configure(moduleOptions);

        services.TryAddSingleton<Serializing>();
        services.TryAddSingleton<BrandExportContentBuilder>();
        services.TryAddSingleton<ICatalogItemPictureUriBuilder, CatalogItemPictureUriBuilder>();

        if (moduleOptions.UseMockData)
        {
            services.TryAddSingleton<ICatalogService, CatalogServiceMock>();
            RegisterQueuePublisher(services, moduleOptions, allowNullPublisher: true);
            return services;
        }

        if (moduleOptions.ConfigureDbContext == null)
        {
            throw new InvalidOperationException("Catalog module requires a configured DbContext.");
        }

        if (moduleOptions.PictureSinkFactory == null)
        {
            throw new InvalidOperationException("Catalog picture sink configuration is required.");
        }

        services.AddSingleton(provider =>
        {
            var builder = new DbContextOptionsBuilder<CatalogDbContext>();
            moduleOptions.ConfigureDbContext(provider, builder);
            return builder.Options;
        });

        services.AddScoped(provider =>
        {
            var options = provider.GetRequiredService<DbContextOptions<CatalogDbContext>>();
            return new CatalogDbContext(options);
        });

        services.AddScoped<ICatalogService, CatalogService>();

        services.AddSingleton(provider =>
        {
            var seedOptions = new CatalogSeedOptions
            {
                UseCustomizationData = moduleOptions.UseCustomizationData
            };
            moduleOptions.ConfigureSeedOptions?.Invoke(seedOptions);
            return seedOptions;
        });

        services.AddSingleton(provider =>
        {
            var initializationOptions = new CatalogInitializationOptions
            {
                UseMockData = moduleOptions.UseMockData
            };
            moduleOptions.ConfigureInitializationOptions?.Invoke(initializationOptions);
            return initializationOptions;
        });

        services.AddSingleton<ICatalogSeedFileProvider>(provider =>
            moduleOptions.SeedFileProviderFactory?.Invoke(provider)
            ?? new ContentRootCatalogSeedFileProvider(provider
                .GetRequiredService<IHostEnvironment>()
                .ContentRootPath));

        services.AddSingleton<ICatalogPictureSink>(provider =>
            moduleOptions.PictureSinkFactory!(provider));

        services.AddSingleton<CatalogItemHiLoSequence>();
        services.AddSingleton(provider =>
        {
            var dbOptions = provider.GetRequiredService<DbContextOptions<CatalogDbContext>>();
            var seedOptions = provider.GetRequiredService<CatalogSeedOptions>();
            var fileProvider = provider.GetRequiredService<ICatalogSeedFileProvider>();
            var pictureSink = provider.GetRequiredService<ICatalogPictureSink>();
            var sequence = provider.GetRequiredService<CatalogItemHiLoSequence>();
            var initializationOptions = provider.GetRequiredService<CatalogInitializationOptions>();

            return new CatalogInitializationService(
                dbOptions,
                seedOptions,
                fileProvider,
                pictureSink,
                sequence,
                initializationOptions);
        });

        services.AddHostedService<CatalogInitializationHostedService>();
        RegisterQueuePublisher(services, moduleOptions, allowNullPublisher: false);

        return services;
    }

    private static void RegisterQueuePublisher(
        IServiceCollection services,
        CatalogModuleOptions options,
        bool allowNullPublisher)
    {
        if (options.QueuePublisherFactory != null)
        {
            services.AddSingleton<ICatalogItemQueuePublisher>(sp => options.QueuePublisherFactory(sp));
            return;
        }

        if (options.ConfigureQueueOptions != null)
        {
            services.AddSingleton(provider =>
            {
                var queueOptions = new CatalogItemQueueOptions();
                options.ConfigureQueueOptions(queueOptions);
                return queueOptions;
            });

            services.AddSingleton<ICatalogItemQueuePublisher>(provider =>
            {
                var queueOptions = provider.GetRequiredService<CatalogItemQueueOptions>();
                return new ServiceBusCatalogItemQueuePublisher(queueOptions);
            });

            return;
        }

        if (allowNullPublisher)
        {
            services.TryAddSingleton<ICatalogItemQueuePublisher, NullCatalogItemQueuePublisher>();
            return;
        }

        throw new InvalidOperationException("Catalog queue publisher must be configured.");
    }
}
