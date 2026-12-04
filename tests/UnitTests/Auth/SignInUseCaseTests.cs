using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.UnitTests.Auth.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace LsBack.UnitTests.Auth;

public class SignInUseCaseTests
{
    private const string Email = "user@example.com";

    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _users = new();
    private readonly FakeRefreshTokenRepository _refreshTokens = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakePasswordHasher _passwords = new();
    private readonly FakeAccessTokenGenerator _accessTokens = new(Now + TimeSpan.FromMinutes(5));
    private readonly FakeRefreshTokenGenerator _refreshTokenGenerator = new("raw-refresh-token");
    private readonly FakeTimeProvider _time = new(Now);

    private SignInUseCase CreateUseCase()
    {
        return new SignInUseCase(
            _users,
            _refreshTokens,
            _unitOfWork,
            _passwords,
            _accessTokens,
            _refreshTokenGenerator,
            _time,
            AuthTestData.TokenPolicy);
    }

    [Fact]
    public async Task ExecuteAsync_with_unknown_email_verifies_against_dummy_hash_and_returns_invalid_credentials()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand("missing@example.com", AuthTestData.Password), CancellationToken.None);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Status);

        var call = Assert.Single(_passwords.VerifyCalls);
        Assert.Equal(AuthTestData.Password, call.Password);
        Assert.Equal(_passwords.DummyHash, call.Hash);
        Assert.Empty(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_wrong_password_returns_invalid_credentials()
    {
        var user = AuthTestData.CreateUser(
            Email, _passwords.Hash(AuthTestData.Password), Now, verified: true);
        _users.Seed(user);

        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, "wrong-password"), CancellationToken.None);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Status);

        var call = Assert.Single(_passwords.VerifyCalls);
        Assert.Equal(user.PasswordHash, call.Hash);
        Assert.Empty(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_unverified_user_returns_email_not_verified()
    {
        var user = AuthTestData.CreateUser(Email, _passwords.Hash(AuthTestData.Password), Now);
        _users.Seed(user);

        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, AuthTestData.Password), CancellationToken.None);

        Assert.Equal(SignInStatus.EmailNotVerified, result.Status);
        Assert.Null(result.Tokens);
        Assert.Empty(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_valid_credentials_returns_tokens_and_stores_hashed_refresh_token()
    {
        var user = AuthTestData.CreateUser(
            Email, _passwords.Hash(AuthTestData.Password), Now, verified: true);
        _users.Seed(user);

        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand("User@Example.COM", AuthTestData.Password), CancellationToken.None);

        Assert.Equal(SignInStatus.Succeeded, result.Status);

        var tokens = Assert.IsType<AuthTokens>(result.Tokens);
        Assert.Equal($"access-token:{user.Id}", tokens.AccessToken);
        Assert.Equal("raw-refresh-token", tokens.RefreshToken);
        Assert.Equal(300, tokens.ExpiresInSeconds);

        var stored = Assert.Single(_refreshTokens.Tokens);
        Assert.Equal(user.Id, stored.UserId);
        Assert.Equal("token-hash:raw-refresh-token", stored.TokenHash);
        Assert.NotEqual("raw-refresh-token", stored.TokenHash);
        Assert.Equal(Now + AuthTestData.TokenPolicy.RefreshTokenLifetime, stored.ExpiresAt);
        Assert.Equal(1, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_invalid_email_returns_validation_error()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand("not-an-email", AuthTestData.Password), CancellationToken.None);

        Assert.Equal(SignInStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("email", errors.Fields.Keys);
        Assert.Empty(_passwords.VerifyCalls);
    }

    [Fact]
    public async Task ExecuteAsync_with_short_wrong_password_returns_invalid_credentials_and_verifies()
    {
        var user = AuthTestData.CreateUser(
            Email, _passwords.Hash(AuthTestData.Password), Now, verified: true);
        _users.Seed(user);

        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, "short"), CancellationToken.None);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Status);

        var call = Assert.Single(_passwords.VerifyCalls);
        Assert.Equal("short", call.Password);
        Assert.Equal(user.PasswordHash, call.Hash);
        Assert.Empty(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_empty_password_returns_validation_error_without_lookup()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, string.Empty), CancellationToken.None);

        Assert.Equal(SignInStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("password", errors.Fields.Keys);
        Assert.Empty(_passwords.VerifyCalls);
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task ExecuteAsync_with_password_longer_than_72_returns_validation_error_without_lookup()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, new string('a', 73)), CancellationToken.None);

        Assert.Equal(SignInStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("password", errors.Fields.Keys);
        Assert.Empty(_passwords.VerifyCalls);
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task ExecuteAsync_with_multibyte_password_over_72_bytes_returns_validation_error_without_lookup()
    {
        var password = string.Concat(Enumerable.Repeat("😀", 25));

        var result = await CreateUseCase().ExecuteAsync(
            new SignInCommand(Email, password), CancellationToken.None);

        Assert.Equal(SignInStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("password", errors.Fields.Keys);
        Assert.Empty(_passwords.VerifyCalls);
        Assert.Empty(_users.Users);
    }
}
