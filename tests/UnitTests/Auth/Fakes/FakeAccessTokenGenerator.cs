using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Users;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
{
    private readonly DateTimeOffset _expiresAt;

    public FakeAccessTokenGenerator(DateTimeOffset expiresAt)
    {
        _expiresAt = expiresAt;
    }

    public AccessToken Generate(User user)
    {
        return new AccessToken($"access-token:{user.Id}", _expiresAt);
    }
}
