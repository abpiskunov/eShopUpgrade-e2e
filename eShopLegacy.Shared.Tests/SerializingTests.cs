using eShopLegacy.Utilities;
using eShopLegacyMVC.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class SerializingTests
    {
        [TestMethod]
        public void SerializeJson_RewindsStream()
        {
            var serializer = new Serializing();
            using var stream = serializer.SerializeJson(new List<BrandExportModel>
            {
                new() { Id = 7, Brand = "Northwind" }
            });

            Assert.AreEqual(0, stream.Position);

            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var payload = reader.ReadToEnd();
            Assert.IsTrue(payload.StartsWith("[{\"Id\":7"));

            var roundTrip = serializer.DeserializeJson<List<BrandExportModel>>(stream);
            Assert.AreEqual(1, roundTrip.Count);
            Assert.AreEqual("Northwind", roundTrip[0].Brand);
        }

        [TestMethod]
        public void DeserializeJson_InvalidPayload_Throws()
        {
            var serializer = new Serializing();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not-json"));

            Assert.ThrowsException<JsonException>(() => serializer.DeserializeJson<List<BrandExportModel>>(stream));
        }
    }
}
