using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using eShopLegacyMVC.Models;

namespace eShopLegacy.Utilities
{
    public class BrandExportContentBuilder
    {
        private readonly Serializing _serializing;

        public BrandExportContentBuilder(Serializing serializing)
        {
            _serializing = serializing ?? throw new ArgumentNullException(nameof(serializing));
        }

        public HttpContent CreateContent(IEnumerable<BrandExportModel> brands)
        {
            if (brands == null)
            {
                throw new ArgumentNullException(nameof(brands));
            }

            var snapshot = brands.ToList();

            var stream = _serializing.SerializeJson(snapshot);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8"
            };
            return content;
        }
    }
}
