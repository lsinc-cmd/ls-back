using LsBack.Domain.Auth;

namespace LsBack.UnitTests.Domain;

public class EmailVerificationCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.FromHours(-3));
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Create_starts_active_with_zero_attempts()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);

        Assert.NotEqual(Guid.Empty, code.Id);
        Assert.Equal(UserId, code.UserId);
        Assert.Equal("code-hash", code.CodeHash);
        Assert.Equal(VerificationCodeStatus.Active, code.Status);
        Assert.Equal(0, code.Attempts);
        Assert.Equal(Now, code.CreatedAt);
        Assert.Equal(Now + Lifetime, code.ExpiresAt);
        Assert.Null(code.UsedAt);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void IsActive_depends_on_expiry(int minutesFromExpiry, bool expected)
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);
        var moment = Now + Lifetime + TimeSpan.FromMinutes(minutesFromExpiry);

        Assert.Equal(expected, code.IsActive(moment));
    }

    [Fact]
    public void IsActive_is_false_when_used()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);

        code.MarkUsed(Now.AddMinutes(1));

        Assert.False(code.IsActive(Now.AddMinutes(2)));
    }

    [Fact]
    public void IsActive_is_false_when_superseded()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);

        code.Supersede();

        Assert.False(code.IsActive(Now.AddMinutes(1)));
    }

    [Fact]
    public void RegisterFailedAttempt_increments_attempts()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);

        code.RegisterFailedAttempt();
        code.RegisterFailedAttempt();

        Assert.Equal(2, code.Attempts);
        Assert.True(code.IsActive(Now.AddMinutes(1)));
    }

    [Fact]
    public void MarkUsed_sets_status_and_timestamp()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);
        var usedAt = Now.AddMinutes(3);

        code.MarkUsed(usedAt);

        Assert.Equal(VerificationCodeStatus.Used, code.Status);
        Assert.Equal(usedAt, code.UsedAt);
    }

    [Fact]
    public void Supersede_sets_status_without_used_timestamp()
    {
        var code = EmailVerificationCode.Create(UserId, "code-hash", Now, Lifetime);

        code.Supersede();

        Assert.Equal(VerificationCodeStatus.Superseded, code.Status);
        Assert.Null(code.UsedAt);
    }
}
