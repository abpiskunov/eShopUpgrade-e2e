using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Hosting;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

/// <summary>
/// Lightweight HTTP server that emulates the subset of Azure Blob Storage semantics required by the
/// storage controllers. Unlike the earlier transport shim this path exercises the full HTTP stack
/// with SAS-authenticated requests, so the real Azure SDK pipeline runs end-to-end.
/// </summary>
internal sealed class InMemoryBlobServer : IDisposable
{
    private const string FixedVersion = "2020-10-02";

    private readonly ConcurrentDictionary<string, ContainerState> _containers = new(StringComparer.Ordinal);
    private readonly string _signature;
    private readonly WebApplication _app;
    private readonly int _port;
    private readonly string _logFilePath = Path.Combine(Path.GetTempPath(), $"blob-server-{Guid.NewGuid():N}.log");
    private readonly string? _accountName;

    public InMemoryBlobServer(string? accountName = null)
    {
        _signature = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        _port = AllocatePort();
        _accountName = accountName;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(InMemoryBlobServer).Assembly.FullName
        });

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, _port);
        });

        _app = builder.Build();
        _app.Map("{**catchAll}", HandleRequestAsync);
        _app.Start();
    }

    public Uri BlobEndpoint => new($"http://127.0.0.1:{_port}/");

    public string SasToken => $"sv={FixedVersion}&sig={_signature}";

    public string LogFilePath => _logFilePath;

    public void EnsureContainerExists(string containerName)
    {
        if (!IsValidContainerName(containerName))
        {
            throw new ArgumentException($"Invalid container name '{containerName}'.", nameof(containerName));
        }

        _containers.GetOrAdd(containerName, _ => new ContainerState());
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _app.StopAsync().GetAwaiter().GetResult();
        _app.DisposeAsync().GetAwaiter().GetResult();
    }

    private async Task HandleRequestAsync(HttpContext context)
    {
        if (!Authorize(context.Request.Query))
        {
            Log($"Unauthorized request to {context.Request.Path}.");
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        Log($"{context.Request.Method} {context.Request.Path}{context.Request.QueryString}");

        if (!HttpMethods.IsGet(context.Request.Method) &&
            !HttpMethods.IsPut(context.Request.Method) &&
            !HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            context.Response.Headers["Allow"] = "GET,PUT,HEAD";
            return;
        }

        var (containerName, blobName) = ParsePath(context.Request.Path);
        var isContainerRequest = IsContainerRequest(context.Request.Query);
        var comp = GetComponent(context.Request.Query);

        if (isContainerRequest && string.IsNullOrEmpty(containerName))
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "InvalidResourceName");
            return;
        }

        if (isContainerRequest && string.IsNullOrEmpty(comp) && HttpMethods.IsPut(context.Request.Method))
        {
            await HandleCreateContainerAsync(context, containerName);
            return;
        }

        if (isContainerRequest && string.Equals(comp, "list", StringComparison.OrdinalIgnoreCase) &&
            HttpMethods.IsGet(context.Request.Method))
        {
            await HandleListBlobsAsync(context, containerName);
            return;
        }

        if (isContainerRequest && string.IsNullOrEmpty(comp) &&
            (HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsGet(context.Request.Method)))
        {
            await HandleContainerPropertiesAsync(context, containerName);
            return;
        }

        if (!string.IsNullOrEmpty(containerName) &&
            string.IsNullOrEmpty(blobName) &&
            (HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsGet(context.Request.Method)))
        {
            await HandleContainerPropertiesAsync(context, containerName);
            return;
        }

        if (string.IsNullOrEmpty(containerName) || string.IsNullOrEmpty(blobName))
        {
            Log($"Container '{containerName}' not found for request '{context.Request.Path}{context.Request.QueryString}'.");
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "ContainerNotFound");
            return;
        }

        if (HttpMethods.IsPut(context.Request.Method))
        {
            await HandleUploadAsync(context, containerName, blobName);
            return;
        }

        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        {
            await HandleDownloadAsync(context, containerName, blobName, includeBody: HttpMethods.IsGet(context.Request.Method));
            return;
        }

        await WriteErrorAsync(context, StatusCodes.Status405MethodNotAllowed, "UnsupportedHttpVerb");
    }

    private async Task HandleCreateContainerAsync(HttpContext context, string containerName)
    {
        if (!IsValidContainerName(containerName))
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "InvalidResourceName");
            return;
        }

        Log($"Creating container '{containerName}'.");
        var state = new ContainerState();
        if (!_containers.TryAdd(containerName, state))
        {
            Log($"Container '{containerName}' already exists.");
            await WriteErrorAsync(context, StatusCodes.Status409Conflict, "ContainerAlreadyExists");
            return;
        }

        state.Touch();
        context.Response.StatusCode = StatusCodes.Status201Created;
        WriteCommonHeaders(context.Response, state);
        context.Response.ContentLength = 0;
    }

    private async Task HandleContainerPropertiesAsync(HttpContext context, string containerName)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            Log($"Container '{containerName}' not found during properties check. Known: {string.Join(',', _containers.Keys)}");
            Log($"Upload attempted against missing container '{containerName}'.");
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "ContainerNotFound");
            return;
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        WriteCommonHeaders(context.Response, container);
        context.Response.ContentLength = 0;
    }

    private async Task HandleListBlobsAsync(HttpContext context, string containerName)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            Log($"Upload attempted for missing container '{containerName}'. Known: {string.Join(',', _containers.Keys)}");
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "ContainerNotFound");
            return;
        }

        var serviceEndpoint = $"{BlobEndpoint.Scheme}://{BlobEndpoint.Host}:{BlobEndpoint.Port}/";
        var blobs = container.Blobs.Values
            .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .Select(blob => new XElement("Blob",
                new XElement("Name", blob.Name),
                new XElement("Properties",
                    new XElement("Last-Modified", blob.LastModified.ToString("R")),
                    new XElement("Etag", $"\"{blob.ETag}\""),
                    new XElement("Content-Length", blob.Content.Length),
                    new XElement("Content-Type", blob.ContentType),
                    new XElement("BlobType", "BlockBlob"),
                    new XElement("AccessTier", "Hot"),
                    new XElement("LeaseStatus", "unlocked"),
                    new XElement("LeaseState", "available"),
                    new XElement("ServerEncrypted", "true"))));

        var document = new XDocument(
            new XElement("EnumerationResults",
                new XAttribute("ServiceEndpoint", serviceEndpoint),
                new XAttribute("ContainerName", containerName),
                new XElement("Blobs", blobs),
                new XElement("NextMarker")));

        var xml = document.ToString(SaveOptions.DisableFormatting);
        if (document.Declaration is not null)
        {
            xml = $"{document.Declaration}{xml}";
        }

        var payload = Encoding.UTF8.GetBytes(xml);
        context.Response.StatusCode = StatusCodes.Status200OK;
        WriteCommonHeaders(context.Response, container);
        context.Response.ContentType = "application/xml";
        context.Response.ContentLength = payload.Length;
        await context.Response.Body.WriteAsync(payload);
    }

    private async Task HandleUploadAsync(HttpContext context, string containerName, string blobName)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "ContainerNotFound");
            return;
        }

        var bytes = await ReadBodyAsync(context.Request);
        var contentType = context.Request.Headers.TryGetValue("x-ms-blob-content-type", out var blobContentType)
            ? blobContentType.ToString()
            : context.Request.ContentType ?? "application/octet-stream";

        var blob = new BlobState(blobName, contentType, bytes);
        container.Blobs[blobName] = blob;
        container.Touch();

        context.Response.StatusCode = StatusCodes.Status201Created;
        WriteCommonHeaders(context.Response, blob);
        context.Response.ContentLength = 0;
    }

    private async Task HandleDownloadAsync(HttpContext context, string containerName, string blobName, bool includeBody)
    {
        if (!_containers.TryGetValue(containerName, out var container) ||
            !container.Blobs.TryGetValue(blobName, out var blob))
        {
            Log($"Download requested for '{containerName}/{blobName}' but it was not found.");
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "BlobNotFound");
            return;
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        WriteCommonHeaders(context.Response, blob);
        context.Response.ContentType = blob.ContentType;
        context.Response.ContentLength = blob.Content.Length;

        if (includeBody)
        {
            await context.Response.Body.WriteAsync(blob.Content);
        }
    }

    private (string ContainerName, string BlobName) ParsePath(PathString path)
    {
        var trimmed = path.Value?.Trim('/') ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            return (string.Empty, string.Empty);
        }

        if (!string.IsNullOrEmpty(_accountName))
        {
            if (trimmed.StartsWith(_accountName + "/", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[_accountName.Length..].TrimStart('/');
            }
            else
            {
                var firstSlash = trimmed.IndexOf('/', StringComparison.Ordinal);
                if (firstSlash >= 0)
                {
                    trimmed = trimmed[(firstSlash + 1)..];
                }
                else
                {
                    return (string.Empty, string.Empty);
                }
            }

            if (string.IsNullOrEmpty(trimmed))
            {
                return (string.Empty, string.Empty);
            }
        }

        var separatorIndex = trimmed.IndexOf('/', StringComparison.Ordinal);
        if (separatorIndex < 0)
        {
            return (Uri.UnescapeDataString(trimmed), string.Empty);
        }

        var container = Uri.UnescapeDataString(trimmed[..separatorIndex]);
        var blob = Uri.UnescapeDataString(trimmed[(separatorIndex + 1)..]);
        return (container, blob);
    }

    private bool Authorize(IQueryCollection query)
    {
        foreach (var (key, value) in query)
        {
            if (string.Equals(key, "sig", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(value, _signature, StringComparison.Ordinal);
            }
        }

        return false;
    }

    private static bool IsContainerRequest(IQueryCollection query) =>
        query.TryGetValue("restype", out var value) &&
        string.Equals(value, "container", StringComparison.OrdinalIgnoreCase);

    private static string? GetComponent(IQueryCollection query) =>
        query.TryGetValue("comp", out var value) ? value.ToString() : null;

    private static async Task<byte[]> ReadBodyAsync(HttpRequest request)
    {
        if (request.ContentLength == 0)
        {
            return Array.Empty<byte>();
        }

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    private static void WriteCommonHeaders(HttpResponse response, IBlobMetadata metadata)
    {
        response.Headers["x-ms-version"] = FixedVersion;
        response.Headers["x-ms-request-id"] = Guid.NewGuid().ToString("N");
        response.Headers["Date"] = DateTimeOffset.UtcNow.ToString("R");
        response.Headers["Last-Modified"] = metadata.LastModified.ToString("R");
        response.Headers["ETag"] = $"\"{metadata.ETag}\"";
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string errorCode)
    {
        context.Response.StatusCode = statusCode;
        context.Response.Headers["x-ms-error-code"] = errorCode;
        context.Response.Headers["x-ms-version"] = FixedVersion;
        context.Response.Headers["x-ms-request-id"] = Guid.NewGuid().ToString("N");
        context.Response.Headers["Date"] = DateTimeOffset.UtcNow.ToString("R");
        context.Response.ContentLength = 0;
        await Task.CompletedTask;
    }

    private static bool IsValidContainerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length < 3 || name.Length > 63)
        {
            return false;
        }

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            var isLetterOrDigit = c is >= 'a' and <= 'z' or >= '0' and <= '9';
            if (!isLetterOrDigit && c != '-')
            {
                return false;
            }

            if (c == '-' && (i == 0 || i == name.Length - 1 || name[i - 1] == '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static int AllocatePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private void Log(string message)
    {
        var entry = $"{DateTimeOffset.UtcNow:o} {message}{Environment.NewLine}";
        File.AppendAllText(_logFilePath, entry);
    }

    private interface IBlobMetadata
    {
        DateTimeOffset LastModified { get; }
        string ETag { get; }
    }

    private sealed class ContainerState : IBlobMetadata
    {
        public ConcurrentDictionary<string, BlobState> Blobs { get; } = new(StringComparer.Ordinal);

        public DateTimeOffset LastModified { get; private set; } = DateTimeOffset.UtcNow;

        public string ETag { get; private set; } = Guid.NewGuid().ToString("N");

        public void Touch()
        {
            LastModified = DateTimeOffset.UtcNow;
            ETag = Guid.NewGuid().ToString("N");
        }
    }

    private sealed class BlobState : IBlobMetadata
    {
        public BlobState(string name, string contentType, byte[] content)
        {
            Name = name;
            ContentType = contentType;
            Content = content;
            LastModified = DateTimeOffset.UtcNow;
            ETag = Guid.NewGuid().ToString("N");
        }

        public string Name { get; }

        public string ContentType { get; }

        public byte[] Content { get; }

        public DateTimeOffset LastModified { get; }

        public string ETag { get; }
    }
}
