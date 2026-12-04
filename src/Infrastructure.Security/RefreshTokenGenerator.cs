using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using LsBack.Application.Auth.Abstractions;

namespace LsBack.Infrastructure.Security;

public sealed class RefreshTokenGenerator : IRefreshTokenGenerator
{
    private const int TokenByteCount = 32;

    public string Generate()
    {
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenByteCount));
    }

    public string Hash(string token)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
