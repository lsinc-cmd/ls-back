using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Users;

namespace LsBack.IntegrationTests;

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

public sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
{
    public AccessToken Generate(User user)
    {
        return new AccessToken($"access-token-{user.Id}", DateTimeOffset.UtcNow.AddMinutes(15));
    }
}

public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public ManualTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow;
    }
}
