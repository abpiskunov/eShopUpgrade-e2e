using eShopLegacyMVC.Controllers.WebApi;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Test.Controllers
{
    [TestClass]
    public class FilesControllerExportTests
    {
        [TestMethod]
        public async Task Get_ReturnsApprovedJsonPayloadAsync()
        {
            using var controller = new FilesController(new FakeCatalogService(new[]
            {
                new CatalogBrand { Id = 1, Brand = "Contoso" },
                new CatalogBrand { Id = 2, Brand = "Fabrikam" }
            }));
            using var response = controller.Get();

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.IsNotNull(response.Content);
            Assert.AreEqual("application/json", response.Content!.Headers.ContentType?.MediaType);
            Assert.AreEqual("utf-8", response.Content.Headers.ContentType?.CharSet);

            var payload = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            Assert.AreEqual("[{\"Id\":1,\"Brand\":\"Contoso\"},{\"Id\":2,\"Brand\":\"Fabrikam\"}]", payload);
        }

        private sealed class FakeCatalogService : ICatalogService
        {
            private readonly IReadOnlyList<CatalogBrand> _catalogBrands;

            public FakeCatalogService(IEnumerable<CatalogBrand> brands)
            {
                _catalogBrands = brands.ToList();
            }

            public IEnumerable<CatalogBrand> GetCatalogBrands() => _catalogBrands;

            public CatalogItem FindCatalogItem(int id) => throw new NotSupportedException();

            public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex) =>
                throw new NotSupportedException();

            public IEnumerable<CatalogType> GetCatalogTypes() => throw new NotSupportedException();

            public void CreateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

            public void UpdateCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

            public void RemoveCatalogItem(CatalogItem catalogItem) => throw new NotSupportedException();

            public void Dispose()
            {
            }
        }
    }
}
