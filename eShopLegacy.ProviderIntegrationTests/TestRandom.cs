using System;
using System.Security.Cryptography;

namespace eShopLegacy.ProviderIntegrationTests;

internal static class TestRandom
{
    internal static int NextPositiveInt()
    {
#if NET472
        using var rng = RandomNumberGenerator.Create();
        var bytes = new byte[4];
        rng.GetBytes(bytes);
        var value = BitConverter.ToInt32(bytes, 0) & int.MaxValue;
        return value == 0 ? 1 : value;
#else
        return RandomNumberGenerator.GetInt32(1, int.MaxValue);
#endif
    }
}
