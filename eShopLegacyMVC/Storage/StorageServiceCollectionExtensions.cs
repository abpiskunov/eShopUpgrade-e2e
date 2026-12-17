using System;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace eShopLegacyMVC.Storage;

#nullable enable

public static class StorageServiceCollectionExtensions
{
    public const string DocumentsSectionName = "Storage:Documents";
    public const string PicturesSectionName = "Storage:Pictures";

    public static IServiceCollection AddStorageModule(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<StorageModuleOptions>? configure = null)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configuration == null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        var moduleOptions = new StorageModuleOptions();
        configure?.Invoke(moduleOptions);

        services.AddSingleton(provider =>
        {
            if (moduleOptions.DocumentStorageFactory is not null)
            {
                return moduleOptions.DocumentStorageFactory(provider);
            }

            var options = BindOptions<DocumentBlobStorageOptions>(
                configuration,
                DocumentsSectionName,
                moduleOptions.ConfigureDocuments);

            return (IDocumentStorage)new AzureBlobDocumentStorage(options);
        });

        services.AddSingleton(provider =>
        {
            if (moduleOptions.PictureStorageFactory is not null)
            {
                return moduleOptions.PictureStorageFactory(provider);
            }

            var options = BindOptions<PictureBlobStorageOptions>(
                configuration,
                PicturesSectionName,
                moduleOptions.ConfigurePictures);

            return (IPictureStorage)new AzureBlobPictureStorage(options);
        });

        return services;
    }

    private static TOptions BindOptions<TOptions>(
        IConfiguration configuration,
        string sectionName,
        Action<TOptions>? configure)
        where TOptions : BlobStorageOptions, new()
    {
        var options = new TOptions();
        configuration.GetSection(sectionName).Bind(options);
        configure?.Invoke(options);
        options.Validate();
        return options;
    }
}
