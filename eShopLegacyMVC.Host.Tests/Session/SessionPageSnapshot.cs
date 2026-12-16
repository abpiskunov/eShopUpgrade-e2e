using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionPageSnapshot
{
    private static readonly Regex HiddenInputRegex = new(@"<input[^>]+type=""hidden""[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ValueRegex = new(@"name=""(?<name>[^""]+)""[^>]*value=""(?<value>[^""]*)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public SessionPageSnapshot(string html)
    {
        Html = html ?? throw new ArgumentNullException(nameof(html));
        Fields = ParseHiddenFields(html);
    }

    public string Html { get; }

    public IReadOnlyDictionary<string, string> Fields { get; }

    public string MachineName => Extract("data-machine-name");
    public string SessionStart => Extract("data-session-start");
    public string DemoInt => Extract("data-demo-int");
    public string DemoString => Extract("data-demo-string");

    private string Extract(string attribute)
    {
        var regex = new Regex($@"{attribute}=""(?<value>[^""]*)""", RegexOptions.IgnoreCase);
        var match = regex.Match(Html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups["value"].Value) : string.Empty;
    }

    private static IReadOnlyDictionary<string, string> ParseHiddenFields(string html)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in HiddenInputRegex.Matches(html))
        {
            var valueMatch = ValueRegex.Match(match.Value);
            if (valueMatch.Success)
            {
                fields[valueMatch.Groups["name"].Value] = WebUtility.HtmlDecode(valueMatch.Groups["value"].Value);
            }
        }

        return fields;
    }
}
