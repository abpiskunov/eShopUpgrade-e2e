using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using System.IO;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Models
{
    public class ApplicationUser : IdentityUser
    {
        public async Task<ClaimsIdentity> GenerateUserIdentityAsync(UserManager<ApplicationUser> manager)
        {
            // Note the authenticationType must match the one defined in CookieAuthenticationOptions.AuthenticationType
            var userIdentity = await manager.CreateIdentityAsync(this, DefaultAuthenticationTypes.ApplicationCookie);
            // Add custom user claims here
            return userIdentity;
        }

        private int? _zipCode = null; 

        public int? ZipCode
        {
            get
            {
                if (_zipCode is null)
                {
                    var baseUrl = eShopLegacyMVC.Services.AppSettings.Get("UserLookup:BaseUrl");
                    if (string.IsNullOrWhiteSpace(baseUrl))
                        throw new System.InvalidOperationException("The 'UserLookup:BaseUrl' app setting is not configured (App Service setting name: UserLookup_BaseUrl).");
                    var uri = string.Format("{0}/UserLookup.svc/zipCode?id={1}", baseUrl.TrimEnd('/'), Id);
                    var req = HttpWebRequest.Create(uri) as HttpWebRequest;
                    req.Method = "GET";
                    req.ServicePoint.Expect100Continue = false;

                    var response = req.GetResponse();
                    var responseStream = response.GetResponseStream();
                    using (var reader = new StreamReader(responseStream))
                    {
                        var zipCode = reader.ReadToEnd();
                        _zipCode = int.Parse(zipCode);
                    }
                }
                return _zipCode;
            }
        }
    }

    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext()
            : base(ResolveConnectionString(), throwIfV1Schema: false)
        {
        }

        // App Service exposes connection strings as SQLAZURECONNSTR_/SQLCONNSTR_/CUSTOMCONNSTR_ variables.
        static string ResolveConnectionString()
        {
            foreach (var prefix in new[] { "SQLAZURECONNSTR_", "SQLCONNSTR_", "CUSTOMCONNSTR_", "" })
            {
                var value = System.Environment.GetEnvironmentVariable(prefix + "IdentityDBContext");
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }

            var configured = System.Configuration.ConfigurationManager.ConnectionStrings["IdentityDBContext"];
            if (configured != null && !string.IsNullOrWhiteSpace(configured.ConnectionString))
                return configured.ConnectionString;

            throw new System.InvalidOperationException(
                "No connection string configured for IdentityDBContext. Set it in the environment (e.g. an Azure SQL connection string in App Service settings).");
        }

        public static ApplicationDbContext Create()
        {
            return new ApplicationDbContext();
        }
    }
}