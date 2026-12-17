using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace eShopLegacyMVC.Test.Models.Infrastructure;

[TestClass]
public sealed class BlobCatalogPictureSinkTests
{
    [TestMethod]
    public void ReplacePictures_InvalidArchive_DoesNotUpload()
    {
        var storage = new Mock<IPictureStorage>(MockBehavior.Strict);
        var sink = new BlobCatalogPictureSink(storage.Object);

        using var invalidArchive = new MemoryStream(new byte[] { 0x42, 0x24 });

        Assert.ThrowsException<InvalidDataException>(() => sink.ReplacePicturesFromArchive(invalidArchive));
        storage.Verify(s => s.UploadAsync(It.IsAny<NamedStreamUpload>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public void ReplacePictures_UploadsEachEntryWithExpectedMimeType()
    {
        var uploads = new List<UploadSnapshot>();
        var storage = new Mock<IPictureStorage>(MockBehavior.Strict);
        storage
            .Setup(s => s.UploadAsync(It.IsAny<NamedStreamUpload>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<NamedStreamUpload, CancellationToken>((upload, _) => uploads.Add(CaptureUpload(upload)));
        var sink = new BlobCatalogPictureSink(storage.Object);

        using var archive = CreateArchive(
            ("existing.png", new byte[] { 0x01, 0x02 }),
            ("new.bin", new byte[] { 0x03 }));

        sink.ReplacePicturesFromArchive(archive);

        Assert.AreEqual(2, uploads.Count);
        Assert.AreEqual("existing.png", uploads[0].FileName);
        Assert.AreEqual("image/png", uploads[0].ContentType);
        Assert.AreEqual(2, uploads[0].Content.Length);
        Assert.AreEqual("new.bin", uploads[1].FileName);
        Assert.AreEqual("application/octet-stream", uploads[1].ContentType);
        Assert.AreEqual(1, uploads[1].Content.Length);
    }

    [TestMethod]
    public void ReplacePictures_RejectsDuplicateNames()
    {
        var storage = new Mock<IPictureStorage>(MockBehavior.Strict);
        var sink = new BlobCatalogPictureSink(storage.Object);

        using var archive = CreateArchive(
            ("dup.png", new byte[] { 0x01 }),
            ("dup.png", new byte[] { 0x02 }));

        Assert.ThrowsException<InvalidOperationException>(() => sink.ReplacePicturesFromArchive(archive));
        storage.Verify(s => s.UploadAsync(It.IsAny<NamedStreamUpload>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public void ReplacePictures_OverwritesSpecifiedEntriesAndLeavesUntouchedOnes()
    {
        var initial = new Dictionary<string, BlobEntry>
        {
            ["keep.jpg"] = new(new byte[] { 0x10, 0x20 }, "image/jpeg"),
            ["replace.png"] = new(new byte[] { 0x30 }, "image/png")
        };
        var storage = new InMemoryPictureStorage(initial);
        var sink = new BlobCatalogPictureSink(storage);

        using var archive = CreateArchive(
            ("replace.png", new byte[] { 0x99, 0x88 }),
            ("new.png", new byte[] { 0x55 }));

        sink.ReplacePicturesFromArchive(archive);

        CollectionAssert.AreEqual(new byte[] { 0x99, 0x88 }, storage.Read("replace.png"));
        CollectionAssert.AreEqual(new byte[] { 0x10, 0x20 }, storage.Read("keep.jpg"));
        CollectionAssert.AreEqual(new byte[] { 0x55 }, storage.Read("new.png"));
    }

    private static UploadSnapshot CaptureUpload(NamedStreamUpload upload)
    {
        using var copy = new MemoryStream();
        upload.Content.CopyTo(copy);
        return new UploadSnapshot(upload.FileName, upload.ContentType, copy.ToArray());
    }

    private sealed record UploadSnapshot(string FileName, string ContentType, byte[] Content);

    private sealed record BlobEntry(byte[] Content, string ContentType);

    private sealed class InMemoryPictureStorage : IPictureStorage
    {
        private readonly Dictionary<string, BlobEntry> _entries;

        public InMemoryPictureStorage(IDictionary<string, BlobEntry> seed)
        {
            _entries = new Dictionary<string, BlobEntry>(seed, StringComparer.OrdinalIgnoreCase);
        }

        public Task UploadAsync(NamedStreamUpload picture, CancellationToken cancellationToken = default)
        {
            using var buffer = new MemoryStream();
            picture.Content.CopyTo(buffer);
            var bytes = buffer.ToArray();
            _entries[picture.FileName] = new BlobEntry(bytes, picture.ContentType);
            return Task.CompletedTask;
        }

        public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken = default)
        {
            if (!_entries.TryGetValue(fileName, out var entry))
            {
                throw new FileNotFoundException(fileName);
            }

            var stream = new MemoryStream(entry.Content, writable: false);
            return Task.FromResult(new StoredFileDownload(fileName, entry.ContentType, stream, ownsStream: true));
        }

        public byte[] Read(string fileName)
        {
            if (!_entries.TryGetValue(fileName, out var entry))
            {
                throw new FileNotFoundException(fileName);
            }

            return entry.Content;
        }
    }

    private static MemoryStream CreateArchive(params (string Name, byte[] Content)[] entries)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var zipEntry = archive.CreateEntry(name);
                using var entryStream = zipEntry.Open();
                entryStream.Write(content, 0, content.Length);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
