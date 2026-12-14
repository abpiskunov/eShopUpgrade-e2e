using eShopLegacy.Utilities;
using eShopLegacyMVC.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class BrandExportContentBuilderTests
    {
        private readonly Serializing _serializing = new();

        [TestMethod]
        public async Task CreateContent_UsesApprovedContractAsync()
        {
            var builder = new BrandExportContentBuilder(_serializing);
            var brands = new List<BrandExportModel>
            {
                new() { Id = 1, Brand = "Contoso" },
                new() { Id = 2, Brand = "Fabrikam" }
            };

            var content = builder.CreateContent(brands);

            Assert.IsInstanceOfType(content, typeof(StreamContent));
            Assert.AreEqual("application/json", content.Headers.ContentType?.MediaType);
            Assert.AreEqual("utf-8", content.Headers.ContentType?.CharSet);

            var payload = await content.ReadAsStringAsync().ConfigureAwait(false);
            Assert.AreEqual("[{\"Id\":1,\"Brand\":\"Contoso\"},{\"Id\":2,\"Brand\":\"Fabrikam\"}]", payload);
        }

        [TestMethod]
        public async Task CreateContent_PreservesEmptyAndNonAsciiBrandsAsync()
        {
            var builder = new BrandExportContentBuilder(_serializing);
            var brands = new List<BrandExportModel>
            {
                new() { Id = 1, Brand = string.Empty },
                new() { Id = 2, Brand = "Ångström" }
            };

            var content = builder.CreateContent(brands);
            var payload = await content.ReadAsStringAsync().ConfigureAwait(false);

            StringAssert.Contains(payload, "\"Brand\":\"\"");
            StringAssert.Contains(payload, "Ångström");
        }
    }
}
