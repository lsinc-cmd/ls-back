using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeVerificationCodeHasher : IVerificationCodeHasher
{
    public string Hash(string code)
    {
        return $"code-hash:{code}";
    }

    public bool Verify(string code, string hash)
    {
        return hash == Hash(code);
    }
}
