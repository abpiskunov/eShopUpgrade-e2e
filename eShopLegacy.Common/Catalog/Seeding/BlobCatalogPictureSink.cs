using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using eShopLegacy.Common.Storage;

namespace eShopLegacy.Catalog.Seeding;

public sealed class BlobCatalogPictureSink : ICatalogPictureSink
{
    private readonly IPictureStorage _storage;

    public BlobCatalogPictureSink(IPictureStorage storage) =>
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));

    public void ReplacePicturesFromArchive(Stream archiveStream)
    {
        using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                continue;
            if (entry.FullName != entry.Name || entry.Name.Contains("\\") ||
                entry.Name.Contains(":") || entry.Name == "." || entry.Name == ".." ||
                !names.Add(entry.Name))
                throw new InvalidOperationException($"Unsafe or duplicate picture archive entry: {entry.FullName}");
        }
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                continue;
            using var content = entry.Open();
            // Blob SDK retries need a seekable stream, not a ZipArchive entry stream.
            using var buffer = new MemoryStream();
            content.CopyTo(buffer);
            buffer.Position = 0;
            var contentType = entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                ? "image/png" : "application/octet-stream";
            _storage.UploadAsync(new NamedStreamUpload(entry.Name, contentType, buffer))
                .GetAwaiter().GetResult();
        }
    }
}
