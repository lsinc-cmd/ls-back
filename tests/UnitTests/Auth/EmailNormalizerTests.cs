using LsBack.Application.Auth;

namespace LsBack.UnitTests.Auth;

public class EmailNormalizerTests
{
    [Fact]
    public void Normalize_trims_surrounding_whitespace()
    {
        Assert.Equal("user@example.com", EmailNormalizer.Normalize("  user@example.com  "));
    }

    [Fact]
    public void Normalize_lowercases_mixed_case_address()
    {
        Assert.Equal("user@example.com", EmailNormalizer.Normalize("User@Example.COM"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_rejects_null_or_whitespace(string? email)
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailNormalizer.Normalize(email!));
    }

    [Theory]
    [InlineData("user@example.com")]
    [InlineData("  user@example.com  ")]
    public void IsValid_accepts_address_with_domain(string email)
    {
        Assert.True(EmailNormalizer.IsValid(email));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ana Souza <ana@example.com>")]
    public void IsValid_rejects_input_without_a_bare_address(string email)
    {
        Assert.False(EmailNormalizer.IsValid(email));
    }

    [Fact]
    public void IsValid_rejects_null()
    {
        Assert.False(EmailNormalizer.IsValid(null));
    }

    [Theory]
    [InlineData("a@b")]
    [InlineData("user@localhost")]
    [InlineData("user@example.com.")]
    [InlineData("user@.example.com")]
    [InlineData("user@example..com")]
    public void IsValid_rejects_unroutable_domains(string email)
    {
        Assert.False(EmailNormalizer.IsValid(email));
    }
}
