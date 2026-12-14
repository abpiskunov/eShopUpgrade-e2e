using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using eShopLegacy.Catalog.Seeding;
using eShopLegacyMVC.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace eShopLegacy.Shared.Tests;

[TestClass]
public class CatalogSeedDataSourceTests
{
    [TestMethod]
    public void GetCatalogTypes_ReturnsDefaults_WhenCustomizationDisabled()
    {
        var sut = new CatalogSeedDataSource(
            new CatalogSeedOptions { UseCustomizationData = false },
            new InMemorySeedFileProvider());

        var result = sut.GetCatalogTypes();

        CollectionAssert.AreEquivalent(
            CatalogSeedDefaults.GetPreconfiguredCatalogTypes().Select(t => t.Type).ToList(),
            result.Select(t => t.Type).ToList());
    }

    [TestMethod]
    public void GetCatalogTypes_UsesCustomizationFiles_WhenPresent()
    {
        var provider = new InMemorySeedFileProvider();
        provider.AddTypesCsv("catalogtype\r\nCustomType");

        var sut = new CatalogSeedDataSource(
            new CatalogSeedOptions { UseCustomizationData = true },
            provider);

        var result = sut.GetCatalogTypes();

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("CustomType", result[0].Type);
    }

    [TestMethod]
    public void GetCatalogItems_UsesFallbackWhenCsvMissing()
    {
        var sut = new CatalogSeedDataSource(
            new CatalogSeedOptions { UseCustomizationData = true },
            new InMemorySeedFileProvider());

        var typeLookup = CatalogSeedDefaults.GetPreconfiguredCatalogTypes().ToDictionary(t => t.Type, t => t.Id);
        var brandLookup = CatalogSeedDefaults.GetPreconfiguredCatalogBrands().ToDictionary(t => t.Brand, t => t.Id);

        var result = sut.GetCatalogItems(typeLookup, brandLookup);

        Assert.AreEqual(CatalogSeedDefaults.GetPreconfiguredCatalogItems().Count(), result.Count);
    }

    [TestMethod]
    public void ReplacePicturesFromArchive_DoesNothing_WhenCustomizationDisabled()
    {
        var sink = new RecordingPictureSink();
        var sut = new CatalogSeedDataSource(
            new CatalogSeedOptions { UseCustomizationData = false },
            new InMemorySeedFileProvider());

        sut.ReplacePicturesFromArchive(sink);

        Assert.IsFalse(sink.WasInvoked);
    }

    [TestMethod]
    public void ReplacePicturesFromArchive_Throws_WhenArchiveMissing()
    {
        var sut = new CatalogSeedDataSource(
            new CatalogSeedOptions { UseCustomizationData = true },
            new InMemorySeedFileProvider());

        Assert.ThrowsException<InvalidOperationException>(() => sut.ReplacePicturesFromArchive(new RecordingPictureSink()));
    }

    private sealed class InMemorySeedFileProvider : ICatalogSeedFileProvider
    {
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

        public Stream? OpenCatalogBrandsCsv() => Open("brands");
        public Stream? OpenCatalogTypesCsv() => Open("types");
        public Stream? OpenCatalogItemsCsv() => Open("items");
        public Stream? OpenCatalogItemsArchive() => Open("archive");

        public void AddTypesCsv(string content) => _files["types"] = Encoding.UTF8.GetBytes(content);
        public void AddItemsCsv(string content) => _files["items"] = Encoding.UTF8.GetBytes(content);
        public void AddBrandsCsv(string content) => _files["brands"] = Encoding.UTF8.GetBytes(content);
        public void AddArchive(byte[] bytes) => _files["archive"] = bytes;

        private Stream? Open(string key) =>
            _files.TryGetValue(key, out var bytes) ? new MemoryStream(bytes, writable: false) : null;
    }

    private sealed class RecordingPictureSink : ICatalogPictureSink
    {
        public bool WasInvoked { get; private set; }

        public void ReplacePicturesFromArchive(Stream archiveStream)
        {
            WasInvoked = true;
        }
    }
}
