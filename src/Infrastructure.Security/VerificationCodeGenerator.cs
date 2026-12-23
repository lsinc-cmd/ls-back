using System.Security.Cryptography;
using LsBack.Application.Auth.Abstractions;

namespace LsBack.Infrastructure.Security;

public sealed class VerificationCodeGenerator : IVerificationCodeGenerator
{
    private const int CodeCount = 1_000_000;

    public string Generate()
    {
        return RandomNumberGenerator.GetInt32(CodeCount).ToString("D6");
    }
}
