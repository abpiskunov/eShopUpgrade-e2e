using System;
using eShopLegacy.Utilities;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Services;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;

namespace eShopLegacyMVC.Controllers.WebApi
{
    public class FilesController : ApiController
    {
        private readonly ICatalogService _service;
        private readonly BrandExportContentBuilder _brandExportContentBuilder;

        public FilesController(ICatalogService service)
            : this(service, new BrandExportContentBuilder(new Serializing()))
        {
        }

        internal FilesController(ICatalogService service, BrandExportContentBuilder brandExportContentBuilder)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _brandExportContentBuilder = brandExportContentBuilder ?? throw new ArgumentNullException(nameof(brandExportContentBuilder));
        }

        public HttpResponseMessage Get()
        {
            var brands = _service.GetCatalogBrands()
                .Select(b => new BrandExportModel
                {
                    Id = b.Id,
                    Brand = b.Brand
                })
                .ToList();

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = _brandExportContentBuilder.CreateContent(brands)
            };

            return response;
        }
    }
}