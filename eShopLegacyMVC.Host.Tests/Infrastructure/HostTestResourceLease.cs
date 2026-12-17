using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class HostTestResourceLease
{
    private const string VariableName = "ESHOP_TEST_RESOURCE_LEASE";
    private static readonly char[] AllowedCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_".ToCharArray();
    private static string? _cached;

    internal static string Require()
    {
        var lease = TryGet();
        if (string.IsNullOrEmpty(lease))
        {
            Assert.Inconclusive($"Set {VariableName} to a unique identifier (for example, eshop-ci-20240201-01) before running host regressions.");
        }

        return lease!;
    }

    internal static string? TryGet()
    {
        if (!string.IsNullOrEmpty(_cached))
        {
            return _cached!;
        }

        var provided = Environment.GetEnvironmentVariable(VariableName)?.Trim();
        if (string.IsNullOrEmpty(provided))
        {
            return null;
        }

        if (provided.Length is < 6 or > 64 || provided.Any(c => !AllowedCharacters.Contains(c)))
        {
            throw new InvalidOperationException($"{VariableName} must be 6-64 characters of letters, numbers, '-' or '_'. Provided value '{provided}' is invalid.");
        }

        _cached = provided;
        return provided;
    }
}
