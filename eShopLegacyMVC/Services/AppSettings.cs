using System;
using System.Configuration;

namespace eShopLegacyMVC.Services
{
    // Resolves an app setting from the environment before Web.config. App Service setting names
    // allow only letters, digits, periods and underscores, so a key such as "UserLookup:BaseUrl"
    // is supplied as "UserLookup_BaseUrl" (also accepted with the APPSETTING_ prefix).
    public static class AppSettings
    {
        public static string Get(string key)
        {
            var envName = key.Replace(':', '_');
            foreach (var name in new[] { "APPSETTING_" + envName, envName })
            {
                var value = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }

            return ConfigurationManager.AppSettings[key];
        }
    }
}
