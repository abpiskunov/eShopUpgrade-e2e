using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Utilities;
using eShopLegacyMVC.Controllers.Api;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using eShopLegacyMVC.ViewModel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Test.Controllers
{
    [TestClass]
    public class FilesControllerExportTests
    {
        [TestMethod]
        public async Task Get_ReturnsContractedJsonPayloadAsync()
        {
            var controller = CreateController(new[]
            {
                new CatalogBrand { Id = 1, Brand = "Contoso" },
                new CatalogBrand { Id = 2, Brand = "Fabrikam" }
            });

            var result = await controller.Get(CancellationToken.None).ConfigureAwait(false);

            var fileResult = result as FileContentResult;
            Assert.IsNotNull(fileResult);
            Assert.AreEqual("application/json; charset=utf-8", fileResult.ContentType);
            Assert.AreEqual("[{\"Id\":1,\"Brand\":\"Contoso\"},{\"Id\":2,\"Brand\":\"Fabrikam\"}]", Encoding.UTF8.GetString(fileResult.FileContents));
            Assert.AreEqual("v1", controller.Response.Headers["X-eShopLegacy-BrandExport-Version"]);
        }

        [TestMethod]
        public async Task Get_NormalizesNullBrandNamesToEmptyStringsAsync()
        {
            var controller = CreateController(new[]
            {
                new CatalogBrand { Id = 5, Brand = null }
            });

            var result = await controller.Get(CancellationToken.None).ConfigureAwait(false);

            var fileResult = result as FileContentResult;
            Assert.IsNotNull(fileResult);
            Assert.AreEqual("[{\"Id\":5,\"Brand\":\"\"}]", Encoding.UTF8.GetString(fileResult.FileContents));
        }

        private FilesController CreateController(IEnumerable<CatalogBrand> brands)
        {
            var service = new FakeCatalogService(brands);
            var builder = new BrandExportContentBuilder(new Serializing());
            var controller = new FilesController(service, builder)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                }
            };
            return controller;
        }

        private sealed class FakeCatalogService : ICatalogService
        {
            private readonly IReadOnlyList<CatalogBrand> _brands;

            public FakeCatalogService(IEnumerable<CatalogBrand> brands)
            {
                _brands = new List<CatalogBrand>(brands);
            }

            public IEnumerable<CatalogBrand> GetCatalogBrands() => _brands;

            public CatalogItem? FindCatalogItem(int id) => throw new NotSupportedException();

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
