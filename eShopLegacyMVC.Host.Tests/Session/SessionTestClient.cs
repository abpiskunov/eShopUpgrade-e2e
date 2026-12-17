using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using eShopLegacyMVC.Host.Tests.Infrastructure;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class SessionTestClient : IDisposable
{
    private const string SessionEndpoint = "/aspnet-session";

    private readonly HttpClient _client;
    private readonly SessionTokens _tokens;
    private readonly TestRequestExceptionRecorder _exceptionRecorder;

    public SessionTestClient(HttpClient client, SessionTokens tokens, TestRequestExceptionRecorder exceptionRecorder)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _exceptionRecorder = exceptionRecorder ?? throw new ArgumentNullException(nameof(exceptionRecorder));
    }

    public SessionTokens Tokens => _tokens;

    public async Task<SessionPageSnapshot> GetSessionPageAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, SessionEndpoint);
        var requestId = AttachRequestId(request);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        ApplyCookies(request);

        var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync();
            ThrowRecordedException(requestId);
            throw new HttpRequestException($"GET {SessionEndpoint} failed with {(int)response.StatusCode}: {content}");
        }
        _exceptionRecorder.TryTake(requestId, out _);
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

        var formContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("__RequestVerificationToken", _tokens.AntiforgeryField!),
            new KeyValuePair<string, string>("DemoItem.IntSessionItem", intValue ?? string.Empty),
            new KeyValuePair<string, string>("DemoItem.StringSessionItem", stringValue ?? string.Empty),
        });

        var request = new HttpRequestMessage(HttpMethod.Post, SessionEndpoint)
        {
            Content = formContent
        };
        var requestId = AttachRequestId(request);

        ApplyCookies(request);

        var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            ThrowRecordedException(requestId);
            throw new HttpRequestException($"POST {SessionEndpoint} failed with {(int)response.StatusCode}: {errorContent}");
        }
        _exceptionRecorder.TryTake(requestId, out _);
        _tokens.ApplyResponseHeaders(response.Headers);
        var html = await response.Content.ReadAsStringAsync();
        return new SessionPageSnapshot(html);
    }

    private static string AttachRequestId(HttpRequestMessage request)
    {
        var requestId = Guid.NewGuid().ToString("N");
        request.Headers.Add(TestRequestExceptionRecorder.RequestHeaderName, requestId);
        return requestId;
    }

    private void ThrowRecordedException(string requestId)
    {
        if (_exceptionRecorder.TryTake(requestId, out var recorded) && recorded is not null)
        {
            ExceptionDispatchInfo.Capture(recorded).Throw();
        }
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
