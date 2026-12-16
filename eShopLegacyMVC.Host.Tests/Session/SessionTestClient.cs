using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionTestClient : IDisposable
{
    private const string SessionEndpoint = "/aspnet-session";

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
        var request = new HttpRequestMessage(HttpMethod.Get, SessionEndpoint);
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

    public async Task<SessionPageSnapshot> SetDemoItemAsync(string? intValue, string? stringValue)
    {
        if (string.IsNullOrEmpty(_tokens.AntiforgeryField))
        {
            throw new InvalidOperationException("An antiforgery token must be acquired via GetSessionPageAsync before posting.");
        }

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("__RequestVerificationToken", _tokens.AntiforgeryField!),
            new KeyValuePair<string, string>("DemoItem.IntSessionItem", intValue ?? string.Empty),
            new KeyValuePair<string, string>("DemoItem.StringSessionItem", stringValue ?? string.Empty),
        });

        var request = new HttpRequestMessage(HttpMethod.Post, SessionEndpoint)
        {
            Content = content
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
