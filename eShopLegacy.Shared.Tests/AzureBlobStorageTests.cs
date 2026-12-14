using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class AzureBlobStorageTests
    {
        [TestMethod]
        public async Task DocumentStorage_NormalizesNamesAndListsBasenames()
        {
            var container = new InMemoryBlobContainer();
            var options = new DocumentBlobStorageOptions { ConnectionString = "UseDevelopmentStorage=true", ContainerName = "docs" };
            var storage = new AzureBlobDocumentStorage(options, container);

            var uploads = new[]
            {
                new NamedStreamUpload(@"c:\temp\alpha.txt", "text/plain", CreateStream("alpha")),
                new NamedStreamUpload("/var/tmp/beta.txt", "text/plain", CreateStream("beta"))
            };

            await storage.UploadAsync(uploads, CancellationToken.None);
            var names = await storage.ListAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "alpha.txt", "beta.txt" }, names.ToArray());
        }

        [TestMethod]
        public async Task DocumentStorage_OverwriteUsesLatestBytes()
        {
            var container = new InMemoryBlobContainer();
            var options = new DocumentBlobStorageOptions { ConnectionString = "UseDevelopmentStorage=true", ContainerName = "docs" };
            var storage = new AzureBlobDocumentStorage(options, container);
            var name = "file.txt";

            await storage.UploadAsync(new[] { new NamedStreamUpload(name, "text/plain", CreateStream("first")) }, CancellationToken.None);
            await storage.UploadAsync(new[] { new NamedStreamUpload(name, "text/plain", CreateStream("second")) }, CancellationToken.None);

            using var download = await storage.DownloadAsync(name, CancellationToken.None);
            using var reader = new StreamReader(download.Content, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: false);
            Assert.AreEqual("second", reader.ReadToEnd());
        }

        [TestMethod]
        public async Task PictureStorage_ReturnsOwnedStream()
        {
            var container = new InMemoryBlobContainer();
            var options = new PictureBlobStorageOptions { ConnectionString = "UseDevelopmentStorage=true", ContainerName = "pics" };
            var storage = new AzureBlobPictureStorage(options, container);
            var name = "dummy.png";

            await storage.UploadAsync(new NamedStreamUpload(name, "image/png", CreateStream("image-bytes")), CancellationToken.None);
            var download = await storage.DownloadAsync(name, CancellationToken.None);

            download.Dispose();
            Assert.ThrowsException<ObjectDisposedException>(() => download.Content.ReadByte());
        }

        [TestMethod]
        public async Task UploadAsync_RejectsTraversalInputs()
        {
            var container = new InMemoryBlobContainer();
            var options = new DocumentBlobStorageOptions { ConnectionString = "UseDevelopmentStorage=true", ContainerName = "docs" };
            var storage = new AzureBlobDocumentStorage(options, container);
            var upload = new NamedStreamUpload("../danger.txt", "text/plain", CreateStream("bad"));

            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => storage.UploadAsync(new[] { upload }, CancellationToken.None));
        }

        private static MemoryStream CreateStream(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

        private sealed class InMemoryBlobContainer : IBlobContainer
        {
            private readonly Dictionary<string, (byte[] Bytes, string ContentType)> _store = new(StringComparer.OrdinalIgnoreCase);

            public Task EnsureCreatedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

            public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            {
                var names = _store.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
                return Task.FromResult<IReadOnlyList<string>>(names);
            }

            public Task UploadAsync(string fileName, string contentType, Stream content, CancellationToken cancellationToken)
            {
                using var ms = new MemoryStream();
                content.CopyTo(ms);
                _store[fileName] = (ms.ToArray(), contentType);
                return Task.CompletedTask;
            }

            public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken)
            {
                if (!_store.TryGetValue(fileName, out var value))
                {
                    throw new FileNotFoundException(fileName);
                }

                var stream = new MemoryStream(value.Bytes, writable: false);
                return Task.FromResult(new StoredFileDownload(fileName, value.ContentType, stream));
            }
        }
    }
}
