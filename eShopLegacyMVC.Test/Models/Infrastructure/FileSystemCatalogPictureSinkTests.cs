using System;
using System.IO;
using System.IO.Compression;
using eShopLegacyMVC.Models.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Test.Models.Infrastructure
{
    [TestClass]
    public class FileSystemCatalogPictureSinkTests
    {
        [TestMethod]
        public void ReplacePicturesFromArchive_InvalidArchive_KeepsExistingFiles()
        {
            var picturesPath = CreateTempDirectory();
            try
            {
                var originalPath = Path.Combine(picturesPath, "existing.png");
                var originalBytes = new byte[] { 1, 2, 3 };
                File.WriteAllBytes(originalPath, originalBytes);

                var sink = new FileSystemCatalogPictureSink(picturesPath);

                using var invalidArchive = new MemoryStream(new byte[] { 0x42, 0x10 });
                Assert.ThrowsException<InvalidDataException>(() => sink.ReplacePicturesFromArchive(invalidArchive));

                CollectionAssert.AreEqual(originalBytes, File.ReadAllBytes(originalPath));
            }
            finally
            {
                Directory.Delete(picturesPath, recursive: true);
            }
        }

        [TestMethod]
        public void ReplacePicturesFromArchive_OverwritesOnlyProvidedEntries()
        {
            var picturesPath = CreateTempDirectory();
            try
            {
                var originalPath = Path.Combine(picturesPath, "existing.png");
                File.WriteAllBytes(originalPath, new byte[] { 0x01 });

                var untouchedPath = Path.Combine(picturesPath, "untouched.png");
                var untouchedBytes = new byte[] { 0x09 };
                File.WriteAllBytes(untouchedPath, untouchedBytes);

                var sink = new FileSystemCatalogPictureSink(picturesPath);

                using var archive = CreateArchive(
                    ("existing.png", new byte[] { 0xFF }),
                    ("new.png", new byte[] { 0x02 }));

                sink.ReplacePicturesFromArchive(archive);

                CollectionAssert.AreEqual(new byte[] { 0xFF }, File.ReadAllBytes(originalPath));
                CollectionAssert.AreEqual(untouchedBytes, File.ReadAllBytes(untouchedPath));
                Assert.IsTrue(File.Exists(Path.Combine(picturesPath, "new.png")));
            }
            finally
            {
                Directory.Delete(picturesPath, recursive: true);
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

        private static string CreateTempDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), $"catalog-pics-{Guid.NewGuid():N}");
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
