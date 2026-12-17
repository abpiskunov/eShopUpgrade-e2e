#nullable enable
using System;
using eShopLegacy.Catalog.Infrastructure;
using eShopLegacy.Catalog.Initialization;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace eShopLegacyMVC.Catalog;

public sealed class CatalogModuleOptions
{
    internal Action<IServiceProvider, DbContextOptionsBuilder<CatalogDbContext>>? ConfigureDbContext { get; private set; }

    internal Func<IServiceProvider, ICatalogSeedFileProvider>? SeedFileProviderFactory { get; private set; }

    internal Func<IServiceProvider, ICatalogPictureSink>? PictureSinkFactory { get; private set; }

    internal Func<IServiceProvider, ICatalogItemQueuePublisher>? QueuePublisherFactory { get; private set; }

    internal Action<CatalogItemQueueOptions>? ConfigureQueueOptions { get; private set; }

    internal Action<CatalogInitializationOptions>? ConfigureInitializationOptions { get; private set; }

    internal Action<CatalogSeedOptions>? ConfigureSeedOptions { get; private set; }

    public bool UseMockData { get; set; }

    public bool UseCustomizationData { get; set; }

    public void ConfigureDbContextWith(Action<IServiceProvider, DbContextOptionsBuilder<CatalogDbContext>> configure)
    {
        ConfigureDbContext = configure ?? throw new ArgumentNullException(nameof(configure));
    }

    public void UseSqlServer(string connectionString, Action<SqlServerDbContextOptionsBuilder>? configure = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string is required.", nameof(connectionString));
        }

        ConfigureDbContextWith((_, builder) =>
        {
            builder.UseSqlServer(connectionString, configure);
        });
    }

    public void UseSeedFileProvider(Func<IServiceProvider, ICatalogSeedFileProvider> factory)
    {
        SeedFileProviderFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public void UsePictureSink(Func<IServiceProvider, ICatalogPictureSink> factory)
    {
        PictureSinkFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public void UseQueuePublisher(Func<IServiceProvider, ICatalogItemQueuePublisher> factory)
    {
        QueuePublisherFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public void ConfigureQueue(Action<CatalogItemQueueOptions> configure)
    {
        ConfigureQueueOptions = configure ?? throw new ArgumentNullException(nameof(configure));
    }

    public void ConfigureInitialization(Action<CatalogInitializationOptions> configure)
    {
        ConfigureInitializationOptions = configure ?? throw new ArgumentNullException(nameof(configure));
    }

    public void ConfigureSeed(Action<CatalogSeedOptions> configure)
    {
        ConfigureSeedOptions = configure ?? throw new ArgumentNullException(nameof(configure));
    }
}
