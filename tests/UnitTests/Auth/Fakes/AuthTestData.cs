using LsBack.Application.Auth.Models;
using LsBack.Domain.Auth;
using LsBack.Domain.Users;

namespace LsBack.UnitTests.Auth.Fakes;

public static class AuthTestData
{
    public const string Name = "Ana";
    public const string Password = "correct-horse";

    public static VerificationPolicy VerificationPolicy { get; } = new(
        TimeSpan.FromMinutes(15),
        TimeSpan.FromSeconds(60),
        5,
        5);

    public static TokenPolicy TokenPolicy { get; } = new(
        TimeSpan.FromMinutes(15),
        TimeSpan.FromDays(30));

    public static User CreateUser(string email, string passwordHash, DateTimeOffset now, bool verified = false)
    {
        var user = User.Create(Name, email, passwordHash, now);

        if (verified)
        {
            user.MarkEmailVerified(now);
        }

        return user;
    }

    public static EmailVerificationCode CreateCode(
        Guid userId,
        string codeHash,
        DateTimeOffset now,
        VerificationPolicy? policy = null)
    {
        return EmailVerificationCode.Create(
            userId, codeHash, now, (policy ?? VerificationPolicy).CodeLifetime);
    }

    public static RefreshToken CreateRefreshToken(
        Guid userId,
        string tokenHash,
        DateTimeOffset now,
        TokenPolicy? policy = null)
    {
        return RefreshToken.Create(
            userId, tokenHash, now, (policy ?? TokenPolicy).RefreshTokenLifetime);
    }
}
