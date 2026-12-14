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
    }
}
