using System;
using System.IO;
using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.Identity;

namespace eShopLegacyMVC.Identity;

public sealed class ApplicationUser : IdentityUser
{
    private static readonly HttpClient ZipCodeClient = CreateZipCodeClient();
    private int? _zipCode;

    public int? ZipCode
    {
        get
        {
            if (_zipCode is null)
            {
                var endpoint = $"UserLookup.svc/zipCode?id={Id}";
                using var response = ZipCodeClient.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                using var stream = response.Content.ReadAsStream();
                if (stream is null)
                {
                    return null;
                }

                using var reader = new StreamReader(stream);
                var rawValue = reader.ReadToEnd();
                if (int.TryParse(rawValue, out var parsed))
                {
                    _zipCode = parsed;
                }
            }

            return _zipCode;
        }
    }

    private static HttpClient CreateZipCodeClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All
        };

        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://10.0.0.42/"),
            DefaultRequestVersion = HttpVersion.Version11
        };
        client.DefaultRequestHeaders.ExpectContinue = false;
        return client;
    }
}
