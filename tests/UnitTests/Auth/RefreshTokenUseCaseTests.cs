using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.UnitTests.Auth.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace LsBack.UnitTests.Auth;

public class RefreshTokenUseCaseTests
{
    private const string RawToken = "raw-refresh-token";
    private const string Email = "user@example.com";

    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _users = new();
    private readonly FakeRefreshTokenRepository _refreshTokens = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAccessTokenGenerator _accessTokens = new(Now + TimeSpan.FromMinutes(5));
    private readonly FakeRefreshTokenGenerator _refreshTokenGenerator = new("new-raw-token");
    private readonly FakeTimeProvider _time = new(Now);

    private RefreshTokenUseCase CreateUseCase()
    {
        return new RefreshTokenUseCase(
            _users,
            _refreshTokens,
            _unitOfWork,
            _accessTokens,
            _refreshTokenGenerator,
            _time,
            AuthTestData.TokenPolicy);
    }

    [Fact]
    public async Task ExecuteAsync_with_active_token_rotates_and_returns_new_pair()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now, verified: true);
        var oldToken = AuthTestData.CreateRefreshToken(
            user.Id, "token-hash:raw-refresh-token", Now);
        _users.Seed(user);
        _refreshTokens.Seed(oldToken);

        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand(RawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.Succeeded, result.Status);

        var tokens = Assert.IsType<AuthTokens>(result.Tokens);
        Assert.Equal($"access-token:{user.Id}", tokens.AccessToken);
        Assert.Equal("new-raw-token", tokens.RefreshToken);
        Assert.Equal(300, tokens.ExpiresInSeconds);

        var newToken = Assert.Single(_refreshTokens.Tokens, token => token.Id != oldToken.Id);
        Assert.Equal(oldToken.ReplacedByTokenId, newToken.Id);
        Assert.Equal("token-hash:new-raw-token", newToken.TokenHash);
        Assert.NotEqual("new-raw-token", newToken.TokenHash);
        Assert.Equal(user.Id, newToken.UserId);
        Assert.Equal(Now + AuthTestData.TokenPolicy.RefreshTokenLifetime, newToken.ExpiresAt);
        Assert.Equal(2, _refreshTokens.Tokens.Count);

        Assert.Equal(Now, oldToken.RevokedAt);
        Assert.NotNull(oldToken.ReplacedByTokenId);
        Assert.False(oldToken.IsActive(Now));
        Assert.Equal(1, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_unknown_token_returns_invalid_token()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand("missing-token"), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.InvalidToken, result.Status);
        Assert.Null(result.Tokens);
        Assert.Empty(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_expired_token_returns_invalid_token()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now, verified: true);
        var expiredAt = Now - AuthTestData.TokenPolicy.RefreshTokenLifetime - TimeSpan.FromSeconds(1);
        var token = AuthTestData.CreateRefreshToken(user.Id, "token-hash:raw-refresh-token", expiredAt);
        _users.Seed(user);
        _refreshTokens.Seed(token);

        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand(RawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.InvalidToken, result.Status);
        Assert.Null(result.Tokens);
        Assert.Single(_refreshTokens.Tokens);
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_revoked_token_returns_invalid_token()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now, verified: true);
        var token = AuthTestData.CreateRefreshToken(user.Id, "token-hash:raw-refresh-token", Now);
        token.Revoke(Now - TimeSpan.FromMinutes(1));
        _users.Seed(user);
        _refreshTokens.Seed(token);

        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand(RawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.InvalidToken, result.Status);
        Assert.Null(result.Tokens);
        Assert.Single(_refreshTokens.Tokens);
    }

    [Fact]
    public async Task ExecuteAsync_with_unknown_user_returns_invalid_token()
    {
        var token = AuthTestData.CreateRefreshToken(
            Guid.NewGuid(), "token-hash:raw-refresh-token", Now);
        _refreshTokens.Seed(token);

        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand(RawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.InvalidToken, result.Status);
        Assert.Null(result.Tokens);
        Assert.Single(_refreshTokens.Tokens);
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_unverified_user_returns_invalid_token()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var token = AuthTestData.CreateRefreshToken(user.Id, "token-hash:raw-refresh-token", Now);
        _users.Seed(user);
        _refreshTokens.Seed(token);

        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand(RawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.InvalidToken, result.Status);
        Assert.Null(result.Tokens);
        Assert.Single(_refreshTokens.Tokens);
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_blank_token_returns_validation_error()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new RefreshTokenCommand("   "), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("refreshToken", errors.Fields.Keys);
        Assert.Empty(_refreshTokens.Tokens);
        Assert.Equal(0, _unitOfWork.Executions);
    }
}
