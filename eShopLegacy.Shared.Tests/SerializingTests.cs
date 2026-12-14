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

            var payload = ReadAllUtf8(stream);
            Assert.IsTrue(payload.StartsWith("[{\"Id\":7"));

            var roundTrip = serializer.DeserializeJson<List<BrandExportModel>>(stream);
            Assert.AreEqual(1, roundTrip.Count);
            Assert.AreEqual("Northwind", roundTrip[0].Brand);
        }

        [TestMethod]
        public void SerializeJson_WithProvidedStream_RewindsAndKeepsStreamOpen()
        {
            var serializer = new Serializing();
            using var destination = new MemoryStream();
            serializer.SerializeJson(new[] { new BrandExportModel { Id = 3, Brand = "AdventureWorks" } }, destination);

            Assert.AreEqual(0, destination.Position);
            Assert.IsTrue(destination.CanWrite);

            destination.Seek(0, SeekOrigin.Begin);
            var payload = ReadAllUtf8(destination);
            StringAssert.Contains(payload, "AdventureWorks");
        }

        [TestMethod]
        public void DeserializeJson_CanRunMultipleTimesAgainstSameStream()
        {
            var serializer = new Serializing();
            using var stream = serializer.SerializeJson(new List<BrandExportModel>
            {
                new() { Id = 10, Brand = "Tailspin" }
            });

            var first = serializer.DeserializeJson<List<BrandExportModel>>(stream);
            var second = serializer.DeserializeJson<List<BrandExportModel>>(stream);

            Assert.AreEqual(first[0].Brand, second[0].Brand);
        }

        [TestMethod]
        public void DeserializeJson_InvalidPayload_Throws()
        {
            var serializer = new Serializing();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not-json"));

            Assert.ThrowsException<JsonException>(() => serializer.DeserializeJson<List<BrandExportModel>>(stream));
        }

            private static string ReadAllUtf8(Stream stream)
            {
                var originalPosition = stream.CanSeek ? stream.Position : 0;
    #if NETFRAMEWORK
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                if (stream.CanSeek)
                {
                    stream.Seek(originalPosition, SeekOrigin.Begin);
                }
                return Encoding.UTF8.GetString(copy.ToArray());
    #else
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                var payload = reader.ReadToEnd();
                if (stream.CanSeek)
                {
                    stream.Seek(originalPosition, SeekOrigin.Begin);
                }
                return payload;
    #endif
            }
    }
}
