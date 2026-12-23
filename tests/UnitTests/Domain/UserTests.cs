using LsBack.Domain.Users;

namespace LsBack.UnitTests.Domain;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Create_starts_pending_with_expected_values()
    {
        var user = User.Create("Ana Souza", "ana@example.com", "hashed-password", Now);

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("Ana Souza", user.Name);
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("hashed-password", user.PasswordHash);
        Assert.Null(user.EmailVerifiedAt);
        Assert.Equal(Now, user.CreatedAt);
        Assert.Equal(Now, user.UpdatedAt);
    }

    [Fact]
    public void Create_copies_normalized_input_verbatim()
    {
        var user = User.Create("  Ana Souza  ", "  ANA@EXAMPLE.COM  ", "  hash  ", Now);

        Assert.Equal("  Ana Souza  ", user.Name);
        Assert.Equal("  ANA@EXAMPLE.COM  ", user.Email);
        Assert.Equal("  hash  ", user.PasswordHash);
    }

    [Fact]
    public void Create_assigns_a_distinct_id_per_user()
    {
        var first = User.Create("Ana", "ana@example.com", "hash", Now);
        var second = User.Create("Bia", "bia@example.com", "hash", Now);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void MarkEmailVerified_sets_verification_and_update_timestamps()
    {
        var user = User.Create("Ana", "ana@example.com", "hash", Now);
        var verifiedAt = Now.AddMinutes(5);

        user.MarkEmailVerified(verifiedAt);

        Assert.Equal(verifiedAt, user.EmailVerifiedAt);
        Assert.Equal(verifiedAt, user.UpdatedAt);
        Assert.Equal(Now, user.CreatedAt);
        Assert.Equal("Ana", user.Name);
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("hash", user.PasswordHash);
    }
}
