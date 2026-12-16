using System;
using System.IO;
using System.IO.Compression;
using eShopLegacy.Catalog.Seeding;

namespace eShopLegacyMVC.Models.Infrastructure
{
    public sealed class FileSystemCatalogPictureSink : ICatalogPictureSink
    {
        private readonly string _picturesPath;

        public FileSystemCatalogPictureSink(string picturesPath)
        {
            if (string.IsNullOrWhiteSpace(picturesPath))
            {
                throw new ArgumentException("Pictures path is required.", nameof(picturesPath));
            }

            _picturesPath = picturesPath;
        }

        public void ReplacePicturesFromArchive(Stream archiveStream)
        {
            if (archiveStream == null)
            {
                throw new ArgumentNullException(nameof(archiveStream));
            }

            Directory.CreateDirectory(_picturesPath);

            var tempDirectory = Path.Combine(Path.GetTempPath(), $"catalog-pictures-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDirectory);

            try
            {
                using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true);
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    var tempFilePath = Path.Combine(tempDirectory, entry.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(tempFilePath)!);

                    using (var entryStream = entry.Open())
                    using (var tempFile = File.Create(tempFilePath))
                    {
                        entryStream.CopyTo(tempFile);
                    }

                    var destinationPath = Path.Combine(_picturesPath, entry.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                    File.Copy(tempFilePath, destinationPath, overwrite: true);
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDirectory))
                    {
                        Directory.Delete(tempDirectory, recursive: true);
                    }
                }
                catch
                {
                    // Swallow cleanup exceptions – existing files are already intact.
                }
            }
        }
    }
}
