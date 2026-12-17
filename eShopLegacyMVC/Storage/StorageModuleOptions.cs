using System;
using eShopLegacy.Common.Storage;

namespace eShopLegacyMVC.Storage;

public sealed class StorageModuleOptions
{
    public Action<DocumentBlobStorageOptions>? ConfigureDocuments { get; set; }

    public Action<PictureBlobStorageOptions>? ConfigurePictures { get; set; }
}
