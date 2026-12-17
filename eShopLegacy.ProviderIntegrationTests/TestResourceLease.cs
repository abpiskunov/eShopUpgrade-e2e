using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.ProviderIntegrationTests;

internal static class TestResourceLease
{
    private const string VariableName = "ESHOP_TEST_RESOURCE_LEASE";
    private static readonly char[] AllowedCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_".ToCharArray();
    private static string? _cached;

    internal static string RequireId()
    {
        if (!string.IsNullOrEmpty(_cached))
        {
            return _cached!;
        }

        var provided = Environment.GetEnvironmentVariable(VariableName)?.Trim();
        if (string.IsNullOrEmpty(provided))
        {
            throw new AssertFailedException($"Set {VariableName} to a unique identifier (for example, eshop-ci-20240201-01) before running provider regressions.");
        }

        if (provided.Length is < 6 or > 64 || provided.Any(c => !AllowedCharacters.Contains(c)))
        {
            throw new AssertFailedException($"{VariableName} must be 6-64 characters of letters, numbers, '-' or '_'. Provided value '{provided}' is invalid.");
        }

        _cached = provided;
        return provided;
    }
}
