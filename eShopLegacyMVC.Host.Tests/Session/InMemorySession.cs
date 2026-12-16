using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace eShopLegacyMVC.Host.Tests.Session;

internal sealed class InMemorySession : ISession
{
    private readonly Dictionary<string, byte[]> _store = new();

    public bool IsAvailable { get; private set; } = true;

    public string Id { get; } = Guid.NewGuid().ToString();

    public IEnumerable<string> Keys => _store.Keys;

    public Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsAvailable = true;
        return Task.CompletedTask;
    }

    public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void Clear() => _store.Clear();

    public void Remove(string key) => _store.Remove(key);

    public void Set(string key, byte[] value) => _store[key] = value;

    public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);

    public void SetRaw(string key, byte[] value) => _store[key] = value;
}
