using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities.Storage;

namespace eShopLegacyMVC.Host.Tests.Storage.Infrastructure;

internal sealed class InMemoryBlobContainer : IBlobContainer
{
    private readonly ConcurrentDictionary<string, (byte[] Bytes, string ContentType)> _store = new(StringComparer.OrdinalIgnoreCase);

    public Task EnsureCreatedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
    {
        var names = _store.Keys
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult<IReadOnlyList<string>>(names);
    }

    public Task UploadAsync(string fileName, string contentType, Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        _store[fileName] = (buffer.ToArray(), contentType);
        return Task.CompletedTask;
    }

    public Task<StoredFileDownload> DownloadAsync(string fileName, CancellationToken cancellationToken)
    {
        if (!_store.TryGetValue(fileName, out var value))
        {
            throw new FileNotFoundException(fileName);
        }

        var stream = new MemoryStream(value.Bytes, writable: false);
        return Task.FromResult(new StoredFileDownload(fileName, value.ContentType, stream));
    }
}
