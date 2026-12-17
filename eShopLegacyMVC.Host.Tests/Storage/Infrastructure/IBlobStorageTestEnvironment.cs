using System;
using System.IO;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal interface IBlobStorageTestEnvironment : IDisposable
{
    string DocumentContainerName { get; }

    string PictureContainerName { get; }

    IDocumentStorage DocumentStorage { get; }

    IPictureStorage PictureStorage { get; }

    string ConnectionString { get; }

    Task UploadDocumentAsync(string fileName, string contentType, string content);

    Task UploadPictureAsync(string fileName, string contentType, Stream content);
}
