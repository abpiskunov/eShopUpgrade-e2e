using System;
using System.Collections.Concurrent;
using eShopLegacyMVC.Diagnostics;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal sealed class TestRequestExceptionRecorder : IRequestExceptionRecorder
{
    public const string RequestHeaderName = "x-eshop-hosttests-request-id";

    private readonly ConcurrentDictionary<string, Exception> _exceptions = new();

    public void Record(string requestId, Exception exception)
    {
        if (string.IsNullOrWhiteSpace(requestId) || exception is null)
        {
            return;
        }

        _exceptions[requestId] = exception;
    }

    public bool TryTake(string requestId, out Exception? exception)
    {
        if (string.IsNullOrWhiteSpace(requestId))
        {
            exception = null;
            return false;
        }

        return _exceptions.TryRemove(requestId, out exception);
    }
}
