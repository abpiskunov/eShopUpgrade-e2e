using System;
using eShopLegacy.Common.Storage;

namespace eShopLegacyMVC.Storage;

#nullable enable

public sealed class StorageModuleOptions
{
    public Action<DocumentBlobStorageOptions>? ConfigureDocuments { get; set; }

    public Action<PictureBlobStorageOptions>? ConfigurePictures { get; set; }

    public Func<IServiceProvider, IDocumentStorage>? DocumentStorageFactory { get; set; }

    public Func<IServiceProvider, IPictureStorage>? PictureStorageFactory { get; set; }
}
