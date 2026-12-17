using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Host.Tests;

internal static partial class AntiForgeryTokenExtractor
{
    private const string TokenFieldName = "__RequestVerificationToken";
    private static readonly Regex TokenRegex = TokenRegexFactory();

    public static async Task<string> ExtractAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();
        var match = TokenRegex.Match(html);
        if (!match.Success)
        {
            throw new InvalidOperationException("Anti-forgery token was not found in the HTML payload.");
        }

        return match.Groups["value"].Value;
    }

    [GeneratedRegex($"name=\"{TokenFieldName}\" type=\"hidden\" value=\"(?<value>[^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TokenRegexFactory();
}
