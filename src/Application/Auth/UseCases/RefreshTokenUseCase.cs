using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Domain.Auth;

namespace LsBack.Application.Auth.UseCases;

public sealed class RefreshTokenUseCase
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAccessTokenGenerator _accessTokenGenerator;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly TimeProvider _timeProvider;
    private readonly TokenPolicy _policy;

    public RefreshTokenUseCase(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IUnitOfWork unitOfWork,
        IAccessTokenGenerator accessTokenGenerator,
        IRefreshTokenGenerator refreshTokenGenerator,
        TimeProvider timeProvider,
        TokenPolicy policy)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _unitOfWork = unitOfWork;
        _accessTokenGenerator = accessTokenGenerator;
        _refreshTokenGenerator = refreshTokenGenerator;
        _timeProvider = timeProvider;
        _policy = policy;
    }

    public async Task<RefreshTokenResult> ExecuteAsync(RefreshTokenCommand command, CancellationToken ct)
    {
        var errors = Validate(command);

        if (errors is not null)
        {
            return new RefreshTokenResult(RefreshTokenStatus.ValidationError, Errors: new ValidationErrors(errors));
        }

        var now = _timeProvider.GetUtcNow();
        var tokenHash = _refreshTokenGenerator.Hash(command.RefreshToken);

        var tokens = await _unitOfWork.ExecuteAsync<AuthTokens?>(async token =>
        {
            var storedToken = await _refreshTokens.FindByHashForUpdateAsync(tokenHash, token);

            if (storedToken is null || !storedToken.IsActive(now))
            {
                return null;
            }

            var user = await _users.FindByIdAsync(storedToken.UserId, token);

            if (user is null || user.EmailVerifiedAt is null)
            {
                return null;
            }

            var accessToken = _accessTokenGenerator.Generate(user);
            var rawToken = _refreshTokenGenerator.Generate();
            var replacement = RefreshToken.Create(
                user.Id, _refreshTokenGenerator.Hash(rawToken), now, _policy.RefreshTokenLifetime);

            await _refreshTokens.AddAsync(replacement, token);
            storedToken.Revoke(now, replacement.Id);

            return new AuthTokens(
                accessToken.Value,
                rawToken,
                Math.Max(0, (int)(accessToken.ExpiresAt - now).TotalSeconds));
        }, ct);

        if (tokens is null)
        {
            return new RefreshTokenResult(RefreshTokenStatus.InvalidToken);
        }

        return new RefreshTokenResult(RefreshTokenStatus.Succeeded, tokens);
    }

    private static Dictionary<string, string[]>? Validate(RefreshTokenCommand command)
    {
        if (!string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return null;
        }

        return new Dictionary<string, string[]>
        {
            ["refreshToken"] = ["Refresh token is required."]
        };
    }
}
