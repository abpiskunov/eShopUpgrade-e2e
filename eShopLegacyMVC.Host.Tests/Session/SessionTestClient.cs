using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionTestClient : IDisposable
{
    private readonly HttpClient _client;
    private readonly SessionTokens _tokens;

    public SessionTestClient(HttpClient client, SessionTokens tokens)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    }

    public SessionTokens Tokens => _tokens;

    public async Task<SessionPageSnapshot> GetSessionPageAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/AspNetSession");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        ApplyCookies(request);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        _tokens.ApplyResponseHeaders(response.Headers);

        var html = await response.Content.ReadAsStringAsync();
        var snapshot = new SessionPageSnapshot(html);
        if (snapshot.Fields.TryGetValue("__RequestVerificationToken", out var token))
        {
            _tokens.AntiforgeryField = token;
        }

        return snapshot;
    }

    public async Task<SessionPageSnapshot> SetDemoItemAsync(string value)
    {
        var formContent = new StringBuilder();
        formContent.Append("__RequestVerificationToken=");
        formContent.Append(Uri.EscapeDataString(_tokens.AntiforgeryField ?? string.Empty));
        formContent.Append("&DemoItem=");
        formContent.Append(Uri.EscapeDataString(value));

        var request = new HttpRequestMessage(HttpMethod.Post, "/AspNetSession")
        {
            Content = new StringContent(formContent.ToString(), Encoding.UTF8, "application/x-www-form-urlencoded")
        };

        ApplyCookies(request);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        _tokens.ApplyResponseHeaders(response.Headers);
        var html = await response.Content.ReadAsStringAsync();
        return new SessionPageSnapshot(html);
    }

    private void ApplyCookies(HttpRequestMessage request)
    {
        var cookieHeader = _tokens.BuildCookieHeader();
        if (!string.IsNullOrEmpty(cookieHeader))
        {
            request.Headers.Add("Cookie", cookieHeader);
        }
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}
