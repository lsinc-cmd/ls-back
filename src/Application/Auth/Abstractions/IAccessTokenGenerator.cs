using LsBack.Domain.Users;

namespace LsBack.Application.Auth.Abstractions;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface IAccessTokenGenerator
{
    AccessToken Generate(User user);
}
