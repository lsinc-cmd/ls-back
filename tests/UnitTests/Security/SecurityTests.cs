using System.Text;
using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Domain.Users;
using LsBack.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LsBack.UnitTests.Security;

public class SecurityTests
{
    private const string Issuer = "ls-back-tests";
    private const string Audience = "ls-back-tests-clients";
    private const string Secret = "0123456789abcdef0123456789abcdef";
    private const string Pepper = "abcdef0123456789abcdef0123456789";
    private const string Password = "correct-horse";

    [Fact]
    public void PasswordHasher_hash_differs_from_password_and_verifies_only_the_right_password()
    {
        var hasher = new PasswordHasher();

        var hash = hasher.Hash(Password);

        Assert.NotEqual(Password, hash);
        Assert.Matches(@"^\$2[aby]\$12\$", hash);
        Assert.True(hasher.Verify(Password, hash));
        Assert.False(hasher.Verify("wrong-horse", hash));
    }

    [Fact]
    public void PasswordHasher_produces_different_hashes_for_the_same_password()
    {
        var hasher = new PasswordHasher();

        Assert.NotEqual(hasher.Hash(Password), hasher.Hash(Password));
    }

    [Fact]
    public void PasswordHasher_dummy_hash_is_valid_bcrypt_and_verifies_nothing()
    {
        var hasher = new PasswordHasher();

        Assert.Matches(@"^\$2[aby]\$12\$[./A-Za-z0-9]{53}$", hasher.DummyHash);
        Assert.False(hasher.Verify(Password, hasher.DummyHash));
        Assert.False(hasher.Verify(string.Empty, hasher.DummyHash));
    }

    [Fact]
    public void PasswordHasher_verify_returns_false_for_malformed_hash()
    {
        var hasher = new PasswordHasher();

        Assert.False(hasher.Verify(Password, "not-a-bcrypt-hash"));
    }

    [Fact]
    public void VerificationCodeGenerator_generates_six_digit_codes()
    {
        var generator = new VerificationCodeGenerator();

        var codes = Enumerable.Range(0, 1_000).Select(_ => generator.Generate()).ToArray();

        Assert.All(codes, code => Assert.Matches(@"^\d{6}$", code));
        Assert.True(codes.Distinct().Count() > 1);
    }

    [Fact]
    public void VerificationCodeHasher_verifies_only_the_same_code_and_pepper()
    {
        var hasher = new VerificationCodeHasher(Pepper);
        var otherPepper = new VerificationCodeHasher("0123456789abcdef0123456789abcdef");

        var hash = hasher.Hash("123456");

        Assert.NotEqual("123456", hash);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.True(hasher.Verify("123456", hash));
        Assert.False(hasher.Verify("654321", hash));
        Assert.False(otherPepper.Verify("123456", hash));
    }

    [Fact]
    public void VerificationCodeHasher_returns_false_for_malformed_hash()
    {
        var hasher = new VerificationCodeHasher(Pepper);

        Assert.False(hasher.Verify("123456", "not-a-hex-hash"));
        Assert.False(hasher.Verify("123456", new string('z', 64)));
    }

    [Fact]
    public void RefreshTokenGenerator_generates_distinct_tokens_and_stable_sha256_hashes()
    {
        var generator = new RefreshTokenGenerator();

        var first = generator.Generate();
        var second = generator.Generate();

        Assert.NotEqual(first, second);

        var hash = generator.Hash(first);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(hash, generator.Hash(first));
        Assert.False(hash.Contains(first, StringComparison.Ordinal));
    }

    [Fact]
    public async Task JwtAccessTokenGenerator_issues_token_with_expected_claims_and_expiry()
    {
        var now = DateTimeOffset.UtcNow;
        var time = new FakeTimeProvider(now);
        var generator = new JwtAccessTokenGenerator(CreateJwtOptions(), time);
        var user = User.Create("Ana", "user@example.com", "password-hash", now);

        var accessToken = generator.Generate(user);

        Assert.Equal(now.AddMinutes(15), accessToken.ExpiresAt);

        var jwt = new JsonWebToken(accessToken.Value);

        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(user.Id.ToString(), jwt.GetClaim("sub").Value);
        Assert.Equal("user@example.com", jwt.GetClaim("email").Value);
        Assert.Equal("Ana", jwt.GetClaim("name").Value);
        Assert.False(string.IsNullOrWhiteSpace(jwt.GetClaim("jti").Value));
        Assert.Equal(now.ToUnixTimeSeconds(), long.Parse(jwt.GetClaim("iat").Value));
        Assert.Equal(now.ToUnixTimeSeconds(), long.Parse(jwt.GetClaim("nbf").Value));
        Assert.Equal(accessToken.ExpiresAt.ToUnixTimeSeconds(), long.Parse(jwt.GetClaim("exp").Value));

        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(accessToken.Value, CreateValidationParameters(Secret));

        Assert.True(result.IsValid, result.Exception?.ToString());
        Assert.Equal(Issuer, result.Claims[JwtRegisteredClaimNames.Iss]);
        Assert.Equal(Audience, result.Claims[JwtRegisteredClaimNames.Aud]);
    }

    [Fact]
    public async Task JwtAccessTokenGenerator_token_is_rejected_with_a_different_secret()
    {
        var now = DateTimeOffset.UtcNow;
        var generator = new JwtAccessTokenGenerator(CreateJwtOptions(), new FakeTimeProvider(now));
        var user = User.Create("Ana", "user@example.com", "password-hash", now);

        var accessToken = generator.Generate(user);

        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(
            accessToken.Value,
            CreateValidationParameters("fedcba9876543210fedcba9876543210"));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AddAuthSecurity_registers_implementations_and_binds_defaults()
    {
        var services = new ServiceCollection();

        var returned = services.AddAuthSecurity(BuildConfiguration(BaseSettings()));

        Assert.Same(services, returned);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.IsType<PasswordHasher>(provider.GetRequiredService<IPasswordHasher>());
        Assert.IsType<VerificationCodeGenerator>(provider.GetRequiredService<IVerificationCodeGenerator>());
        Assert.IsType<VerificationCodeHasher>(provider.GetRequiredService<IVerificationCodeHasher>());
        Assert.IsType<RefreshTokenGenerator>(provider.GetRequiredService<IRefreshTokenGenerator>());
        Assert.IsType<JwtAccessTokenGenerator>(provider.GetRequiredService<IAccessTokenGenerator>());

        var jwtOptions = provider.GetRequiredService<JwtOptions>();
        Assert.Equal(Issuer, jwtOptions.Issuer);
        Assert.Equal(Audience, jwtOptions.Audience);
        Assert.Equal(15, jwtOptions.AccessTokenMinutes);
        Assert.Equal(30, jwtOptions.RefreshTokenDays);
        Assert.Same(jwtOptions, provider.GetRequiredService<JwtOptions>());

        var verification = provider.GetRequiredService<VerificationPolicy>();
        Assert.Equal(TimeSpan.FromMinutes(15), verification.CodeLifetime);
        Assert.Equal(TimeSpan.FromSeconds(60), verification.ResendCooldown);
        Assert.Equal(5, verification.MaxCodesPerHour);
        Assert.Equal(5, verification.MaxAttempts);

        var tokens = provider.GetRequiredService<TokenPolicy>();
        Assert.Equal(TimeSpan.FromMinutes(15), tokens.AccessTokenLifetime);
        Assert.Equal(TimeSpan.FromDays(30), tokens.RefreshTokenLifetime);
    }

    [Fact]
    public void AddAuthSecurity_binds_explicit_values()
    {
        var settings = BaseSettings();
        settings["Jwt:AccessTokenMinutes"] = "7";
        settings["Jwt:RefreshTokenDays"] = "14";
        settings["Verification:CodeLifetimeMinutes"] = "3";
        settings["Verification:ResendCooldownSeconds"] = "30";
        settings["Verification:MaxCodesPerHour"] = "4";
        settings["Verification:MaxAttempts"] = "2";

        var services = new ServiceCollection();
        services.AddAuthSecurity(BuildConfiguration(settings));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        var jwtOptions = provider.GetRequiredService<JwtOptions>();
        Assert.Equal(7, jwtOptions.AccessTokenMinutes);
        Assert.Equal(14, jwtOptions.RefreshTokenDays);

        var verification = provider.GetRequiredService<VerificationPolicy>();
        Assert.Equal(TimeSpan.FromMinutes(3), verification.CodeLifetime);
        Assert.Equal(TimeSpan.FromSeconds(30), verification.ResendCooldown);
        Assert.Equal(4, verification.MaxCodesPerHour);
        Assert.Equal(2, verification.MaxAttempts);

        var tokens = provider.GetRequiredService<TokenPolicy>();
        Assert.Equal(TimeSpan.FromMinutes(7), tokens.AccessTokenLifetime);
        Assert.Equal(TimeSpan.FromDays(14), tokens.RefreshTokenLifetime);
    }

    [Theory]
    [InlineData("Jwt:Secret", null)]
    [InlineData("Jwt:Secret", "")]
    [InlineData("Jwt:Secret", "too-short-secret")]
    [InlineData("Jwt:Issuer", null)]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", null)]
    [InlineData("Jwt:Audience", "")]
    [InlineData("Verification:CodePepper", null)]
    [InlineData("Verification:CodePepper", "")]
    [InlineData("Verification:CodePepper", "too-short-pepper")]
    public void AddAuthSecurity_throws_when_required_setting_is_missing_or_invalid(string key, string? value)
    {
        var settings = BaseSettings();
        settings[key] = value;

        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(
            () => services.AddAuthSecurity(BuildConfiguration(settings)));
    }

    [Fact]
    public void AddAuthSecurity_throws_when_numeric_setting_is_not_a_number()
    {
        var settings = BaseSettings();
        settings["Jwt:AccessTokenMinutes"] = "fifteen";

        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(
            () => services.AddAuthSecurity(BuildConfiguration(settings)));
    }

    [Fact]
    public void JwtOptions_ToString_does_not_expose_secret()
    {
        var options = CreateJwtOptions();

        var text = options.ToString();

        Assert.DoesNotContain(Secret, text);
        Assert.Contains("***", text);
        Assert.Contains(Issuer, text);
    }

    [Fact]
    public void VerificationOptions_ToString_does_not_expose_pepper()
    {
        var options = new VerificationOptions(Pepper, 15, 60, 5, 5);

        var text = options.ToString();

        Assert.DoesNotContain(Pepper, text);
        Assert.Contains("***", text);
    }

    private static JwtOptions CreateJwtOptions()
    {
        return new JwtOptions(Issuer, Audience, Secret, 15, 30);
    }

    private static TokenValidationParameters CreateValidationParameters(string secret)
    {
        return new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.Zero,
            ValidateLifetime = true
        };
    }

    private static Dictionary<string, string?> BaseSettings()
    {
        return new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience,
            ["Jwt:Secret"] = Secret,
            ["Verification:CodePepper"] = Pepper
        };
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> settings)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }
}
