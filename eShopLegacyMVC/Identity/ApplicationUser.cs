using System.IO;
using System.Net;
using Microsoft.AspNetCore.Identity;

namespace eShopLegacyMVC.Identity;

public sealed class ApplicationUser : IdentityUser
{
    private int? _zipCode;

    public int? ZipCode
    {
        get
        {
            if (_zipCode is null)
            {
                var uri = $"http://10.0.0.42/UserLookup.svc/zipCode?id={Id}";
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = WebRequestMethods.Http.Get;
                request.ServicePoint.Expect100Continue = false;

                using var response = request.GetResponse();
                using var stream = response.GetResponseStream();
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
}
