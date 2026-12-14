using System;
using eShopLegacy.Common.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class FileNameNormalizerTests
    {
        [TestMethod]
        public void Normalize_RemovesDirectoriesAndDrives()
        {
            var normalized = FileNameNormalizer.Normalize(@"c:\data\pics\photo.png");
            Assert.AreEqual("photo.png", normalized);
        }

        [TestMethod]
        public void Normalize_RejectsTraversal()
        {
            Assert.ThrowsException<InvalidOperationException>(() => FileNameNormalizer.Normalize("../secret.txt"));
        }

        [TestMethod]
        public void Normalize_RejectsTrimmedTraversalSegments()
        {
            Assert.ThrowsException<InvalidOperationException>(() => FileNameNormalizer.Normalize("dir/ .. "));
            Assert.ThrowsException<InvalidOperationException>(() => FileNameNormalizer.Normalize("dir/ . "));
        }

        [TestMethod]
        public void Normalize_RejectsStandardInvalidCharactersRegardlessOfPlatform()
        {
            Assert.ThrowsException<InvalidOperationException>(() => FileNameNormalizer.Normalize("bad*.txt"));
            Assert.ThrowsException<InvalidOperationException>(() => FileNameNormalizer.Normalize("file:stream.txt"));
        }

        [TestMethod]
        public void Normalize_ReturnsTrimmedBasename()
        {
            var normalized = FileNameNormalizer.Normalize("  uploads /  my-file .txt  ");
            Assert.AreEqual("my-file .txt", normalized);
        }
    }
}
