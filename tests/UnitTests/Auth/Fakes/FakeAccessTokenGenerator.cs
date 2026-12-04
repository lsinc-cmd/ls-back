using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Users;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
{
    public AccessToken Generate(User user)
    {
        return new AccessToken($"access-token:{user.Id}", DateTimeOffset.UnixEpoch);
    }
}
