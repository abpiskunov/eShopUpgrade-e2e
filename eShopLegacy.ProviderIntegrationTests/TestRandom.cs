using System;
using System.Security.Cryptography;

namespace eShopLegacy.ProviderIntegrationTests;

internal static class TestRandom
{
    internal static int NextPositiveInt()
    {
        return RandomNumberGenerator.GetInt32(1, int.MaxValue);
    }
}
