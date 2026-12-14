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
            var directory = new DirectoryInfo(_picturesPath);
            foreach (var file in directory.GetFiles())
            {
                file.Delete();
            }

            using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                var destinationPath = Path.Combine(_picturesPath, entry.Name);
                entry.ExtractToFile(destinationPath, overwrite: true);
            }
        }
    }
}
