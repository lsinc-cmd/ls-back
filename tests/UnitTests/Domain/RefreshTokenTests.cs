using LsBack.Domain.Auth;

namespace LsBack.UnitTests.Domain;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.FromHours(-3));
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Create_starts_active_with_expected_values()
    {
        var token = RefreshToken.Create(UserId, "token-hash", Now, Lifetime);

        Assert.NotEqual(Guid.Empty, token.Id);
        Assert.Equal(UserId, token.UserId);
        Assert.Equal("token-hash", token.TokenHash);
        Assert.Equal(Now, token.CreatedAt);
        Assert.Equal(Now + Lifetime, token.ExpiresAt);
        Assert.Null(token.RevokedAt);
        Assert.Null(token.ReplacedByTokenId);
        Assert.True(token.IsActive(Now));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void IsActive_depends_on_expiry(int minutesFromExpiry, bool expected)
    {
        var token = RefreshToken.Create(UserId, "token-hash", Now, Lifetime);
        var moment = Now + Lifetime + TimeSpan.FromMinutes(minutesFromExpiry);

        Assert.Equal(expected, token.IsActive(moment));
    }

    [Fact]
    public void Revoke_sets_revocation_timestamp_and_deactivates_token()
    {
        var token = RefreshToken.Create(UserId, "token-hash", Now, Lifetime);
        var revokedAt = Now.AddDays(1);

        token.Revoke(revokedAt);

        Assert.Equal(revokedAt, token.RevokedAt);
        Assert.Null(token.ReplacedByTokenId);
        Assert.False(token.IsActive(revokedAt));
    }

    [Fact]
    public void Revoke_records_replacement_token()
    {
        var token = RefreshToken.Create(UserId, "token-hash", Now, Lifetime);
        var replacementId = Guid.NewGuid();

        token.Revoke(Now.AddDays(1), replacementId);

        Assert.Equal(replacementId, token.ReplacedByTokenId);
    }
}
