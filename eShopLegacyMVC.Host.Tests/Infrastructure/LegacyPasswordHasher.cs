using System;
using System.Security.Cryptography;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal static class LegacyPasswordHasher
{
    private const int FormatMarker = 0x00;
    private const int SaltSize = 16;
    private const int SubKeyLength = 32;
    private const int IterationCount = 1000;

    public static string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        Span<byte> salt = stackalloc byte[SaltSize];
        RandomNumberGenerator.Fill(salt);

        var subKey = GenerateSubKey(password, salt.ToArray());

        var outputBytes = new byte[1 + SaltSize + SubKeyLength];
        outputBytes[0] = FormatMarker;
        Buffer.BlockCopy(salt.ToArray(), 0, outputBytes, 1, SaltSize);
        Buffer.BlockCopy(subKey, 0, outputBytes, 1 + SaltSize, SubKeyLength);

        return Convert.ToBase64String(outputBytes);
    }

    public static bool Verify(string hashedPassword, string password)
    {
        if (string.IsNullOrEmpty(hashedPassword) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(hashedPassword);
        }
        catch (FormatException)
        {
            return false;
        }

        if (decoded.Length != 1 + SaltSize + SubKeyLength || decoded[0] != FormatMarker)
        {
            return false;
        }

        var salt = new byte[SaltSize];
        Buffer.BlockCopy(decoded, 1, salt, 0, SaltSize);
        var storedSubKey = new byte[SubKeyLength];
        Buffer.BlockCopy(decoded, 1 + SaltSize, storedSubKey, 0, SubKeyLength);

        var generated = GenerateSubKey(password, salt);
        return CryptographicOperations.FixedTimeEquals(storedSubKey, generated);
    }

    private static byte[] GenerateSubKey(string password, byte[] salt)
    {
        using var deriveBytes = new Rfc2898DeriveBytes(password, salt, IterationCount, HashAlgorithmName.SHA1);
        return deriveBytes.GetBytes(SubKeyLength);
    }
}
