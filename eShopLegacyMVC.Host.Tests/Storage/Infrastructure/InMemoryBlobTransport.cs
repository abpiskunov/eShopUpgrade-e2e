using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.AspNetCore.WebUtilities;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

/// <summary>
/// An <see cref="HttpPipelineTransport"/> that emulates a subset of the Azure Blob Storage
/// service so the real <see cref="Azure.Storage.Blobs.BlobContainerClient"/> can run against
/// disposable in-memory containers during integration tests.
/// </summary>
internal sealed class InMemoryBlobTransport : HttpPipelineTransport
{
    private static readonly string FixedVersion = "2020-10-02";
    private static readonly HttpClientTransport FallbackTransport = new();

    private readonly ConcurrentDictionary<string, ContainerState> _containers = new(StringComparer.OrdinalIgnoreCase);

    public override Request CreateRequest()
    {
        return FallbackTransport.CreateRequest();
    }

    public override void Process(HttpMessage message)
    {
        ProcessInternal(message).GetAwaiter().GetResult();
    }

    public override ValueTask ProcessAsync(HttpMessage message)
    {
        return ProcessInternal(message);
    }

    private async ValueTask ProcessInternal(HttpMessage message)
    {
        var request = message.Request;
        var uri = request.Uri.ToUri();
        var (containerName, blobName) = ParsePath(uri);

        var query = QueryHelpers.ParseQuery(uri.Query);
        var isContainerRequest = query.TryGetValue("restype", out var restype) &&
                                 string.Equals(restype, "container", StringComparison.OrdinalIgnoreCase);
        var comp = query.TryGetValue("comp", out var compValue) ? compValue.ToString() : null;

        if (request.Method == RequestMethod.Put && isContainerRequest && string.IsNullOrEmpty(comp))
        {
            HandleCreateContainer(message, containerName);
            return;
        }

        if (request.Method == RequestMethod.Get && isContainerRequest && string.Equals(comp, "list", StringComparison.OrdinalIgnoreCase))
        {
            HandleListBlobs(message, containerName, uri);
            return;
        }

        if (isContainerRequest && string.IsNullOrEmpty(comp) &&
            (request.Method == RequestMethod.Head || request.Method == RequestMethod.Get))
        {
            HandleContainerProperties(message, containerName);
            return;
        }

        if (string.IsNullOrEmpty(containerName))
        {
            throw new InvalidOperationException($"Container segment missing in path '{uri}'.");
        }

        if (string.IsNullOrEmpty(blobName))
        {
            throw new NotSupportedException($"Unsupported request '{request.Method}' for container '{containerName}'.");
        }

        if (request.Method == RequestMethod.Put)
        {
            await HandleUploadAsync(message, containerName, blobName).ConfigureAwait(false);
            return;
        }

        if (request.Method == RequestMethod.Get)
        {
            HandleDownload(message, containerName, blobName, includeBody: true);
            return;
        }

        if (request.Method == RequestMethod.Head)
        {
            HandleDownload(message, containerName, blobName, includeBody: false);
            return;
        }

        throw new NotSupportedException($"Unsupported verb '{request.Method}' for blob '{blobName}'.");
    }

    private void HandleCreateContainer(HttpMessage message, string containerName)
    {
        var container = new ContainerState();
        var created = _containers.TryAdd(containerName, container);
        var response = CreateResponse(created ? 201 : 409);
        if (created)
        {
            var now = DateTimeOffset.UtcNow;
            container.LastModified = now;
            container.ETag = GenerateETag();
            response.AddHeader("Last-Modified", now.ToString("R"));
            response.AddHeader("ETag", $"\"{container.ETag}\"");
        }

        message.Response = response;
    }

    private void HandleContainerProperties(HttpMessage message, string containerName)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            var notFoundResponse = CreateResponse(404);
            notFoundResponse.AddHeader("x-ms-error-code", "ContainerNotFound");
            message.Response = notFoundResponse;
            return;
        }

        var response = CreateResponse(200);
        response.AddHeader("Last-Modified", container.LastModified.ToString("R"));
        response.AddHeader("ETag", $"\"{container.ETag}\"");
        response.AddHeader("Content-Length", "0");
        message.Response = response;
    }

    private void HandleListBlobs(HttpMessage message, string containerName, Uri uri)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            var notFoundResponse = CreateResponse(404);
            notFoundResponse.AddHeader("x-ms-error-code", "ContainerNotFound");
            message.Response = notFoundResponse;
            return;
        }

        var serviceEndpoint = $"{uri.Scheme}://{uri.Host}/";
        var blobs = container.Blobs.Values
            .OrderBy(blob => blob.Name, StringComparer.OrdinalIgnoreCase)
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
        document.Declaration = new XDeclaration("1.0", "utf-8", "yes");

        var payload = Encoding.UTF8.GetBytes(document.ToString(SaveOptions.DisableFormatting));
        var response = CreateResponse(200);
        response.AddHeader("Content-Type", "application/xml");
        response.AddHeader("Content-Length", payload.Length.ToString());
        response.SetContent(payload);
        message.Response = response;
    }

    private async Task HandleUploadAsync(HttpMessage message, string containerName, string blobName)
    {
        if (!_containers.TryGetValue(containerName, out var container))
        {
            var notFoundResponse = CreateResponse(404);
            notFoundResponse.AddHeader("x-ms-error-code", "ContainerNotFound");
            message.Response = notFoundResponse;
            return;
        }

        var contentType = message.Request.Headers.TryGetValue("x-ms-blob-content-type", out var blobContentType)
            ? blobContentType.ToString()
            : message.Request.Headers.TryGetValue("Content-Type", out var directContentType)
                ? directContentType.ToString()
                : "application/octet-stream";

        var bytes = await ReadRequestBodyAsync(message.Request.Content).ConfigureAwait(false);

        var blob = new BlobState(blobName, contentType, bytes, DateTimeOffset.UtcNow, GenerateETag());
        container.Blobs[blobName] = blob;
        container.LastModified = blob.LastModified;

        var response = CreateResponse(201);
        response.AddHeader("Content-Length", "0");
        response.AddHeader("Last-Modified", blob.LastModified.ToString("R"));
        response.AddHeader("ETag", $"\"{blob.ETag}\"");
        message.Response = response;
    }

    private void HandleDownload(HttpMessage message, string containerName, string blobName, bool includeBody)
    {
        if (!_containers.TryGetValue(containerName, out var container) ||
            !container.Blobs.TryGetValue(blobName, out var blob))
        {
            var notFoundResponse = CreateResponse(404);
            notFoundResponse.AddHeader("x-ms-error-code", "BlobNotFound");
            message.Response = notFoundResponse;
            return;
        }

        var response = CreateResponse(200);
        response.AddHeader("Content-Length", blob.Content.Length.ToString());
        response.AddHeader("Content-Type", blob.ContentType);
        response.AddHeader("Last-Modified", blob.LastModified.ToString("R"));
        response.AddHeader("ETag", $"\"{blob.ETag}\"");

        if (includeBody)
        {
            response.SetContent(blob.Content);
        }

        message.Response = response;
    }

    private static (string ContainerName, string BlobName) ParsePath(Uri uri)
    {
        var trimmed = uri.AbsolutePath.Trim('/');
        if (string.IsNullOrEmpty(trimmed))
        {
            return (string.Empty, string.Empty);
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

    private static async Task<byte[]> ReadRequestBodyAsync(RequestContent? content)
    {
        if (content is null)
        {
            return Array.Empty<byte>();
        }

        using var buffer = new MemoryStream();
        await content.WriteToAsync(buffer, CancellationToken.None).ConfigureAwait(false);
        return buffer.ToArray();
    }

    private static InMemoryResponse CreateResponse(int statusCode)
    {
        var response = new InMemoryResponse(statusCode);
        response.AddHeader("x-ms-version", FixedVersion);
        response.AddHeader("x-ms-request-id", Guid.NewGuid().ToString("N"));
        response.AddHeader("Date", DateTimeOffset.UtcNow.ToString("R"));
        return response;
    }

    private static string GenerateETag() => Guid.NewGuid().ToString("N");

    private sealed class ContainerState
    {
        public ConcurrentDictionary<string, BlobState> Blobs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public DateTimeOffset LastModified { get; set; } = DateTimeOffset.UtcNow;

        public string ETag { get; set; } = GenerateETag();
    }

    private sealed record BlobState(string Name, string ContentType, byte[] Content, DateTimeOffset LastModified, string ETag);

    private sealed class InMemoryResponse : Response
    {
        private readonly Dictionary<string, List<string>> _headers = new(StringComparer.OrdinalIgnoreCase);
        private ResponseHeaders? _responseHeaders;
        private Stream? _contentStream;
        private int _status;
        private string _reasonPhrase = string.Empty;
        private string _clientRequestId = string.Empty;

        public InMemoryResponse(int status)
        {
            _status = status;
        }

        public override int Status => _status;

        public override string ReasonPhrase => _reasonPhrase;

        public override Stream? ContentStream
        {
            get => _contentStream;
            set => _contentStream = value;
        }

        public override string ClientRequestId
        {
            get => _clientRequestId;
            set => _clientRequestId = value ?? string.Empty;
        }

        public override ResponseHeaders Headers =>
            _responseHeaders ??= (ResponseHeaders)Activator.CreateInstance(
                typeof(ResponseHeaders),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                args: new object[] { this },
                culture: null)!;

        public void AddHeader(string name, string value) => AddHeaderCore(name, value);

        public void SetStatus(int status, string? reasonPhrase = null)
        {
            _status = status;
            _reasonPhrase = reasonPhrase ?? string.Empty;
        }

        public void SetContent(byte[] bytes)
        {
            _contentStream?.Dispose();
            _contentStream = new MemoryStream(bytes, writable: false);
        }

        public override void Dispose()
        {
            _contentStream?.Dispose();
        }

        protected override bool TryGetHeader(string name, out string value)
        {
            if (_headers.TryGetValue(name, out var values) && values.Count > 0)
            {
                value = values[0];
                return true;
            }

            value = string.Empty;
            return false;
        }

        protected override bool TryGetHeaderValues(string name, out IEnumerable<string> values)
        {
            if (_headers.TryGetValue(name, out var headerValues))
            {
                values = headerValues;
                return true;
            }

            values = Array.Empty<string>();
            return false;
        }

        protected override bool ContainsHeader(string name) => _headers.ContainsKey(name);

        protected override IEnumerable<HttpHeader> EnumerateHeaders()
        {
            foreach (var pair in _headers)
            {
                foreach (var headerValue in pair.Value)
                {
                    yield return new HttpHeader(pair.Key, headerValue);
                }
            }
        }

        private void AddHeaderCore(string name, string value)
        {
            if (!_headers.TryGetValue(name, out var values))
            {
                values = new List<string>(capacity: 1);
                _headers[name] = values;
            }

            values.Add(value);
        }
    }
}
