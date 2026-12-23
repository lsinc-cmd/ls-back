using System.Security.Cryptography;
using System.Text;
using LsBack.Application.Auth.Abstractions;

namespace LsBack.Infrastructure.Security;

public sealed class VerificationCodeHasher : IVerificationCodeHasher
{
    private const int HashLength = 32;
    private readonly byte[] _pepperBytes;

    public VerificationCodeHasher(string pepper)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pepper);

        _pepperBytes = Encoding.UTF8.GetBytes(pepper);
    }

    public string Hash(string code)
    {
        Span<byte> hash = stackalloc byte[HashLength];
        HMACSHA256.HashData(_pepperBytes, Encoding.UTF8.GetBytes(code), hash);

        return Convert.ToHexStringLower(hash);
    }

    public bool Verify(string code, string hash)
    {
        if (hash is null || hash.Length != HashLength * 2)
        {
            return false;
        }

        byte[] expected;

        try
        {
            expected = Convert.FromHexString(hash);
        }
        catch (FormatException)
        {
            return false;
        }

        Span<byte> computed = stackalloc byte[HashLength];
        HMACSHA256.HashData(_pepperBytes, Encoding.UTF8.GetBytes(code), computed);

        return CryptographicOperations.FixedTimeEquals(computed, expected);
    }
}
