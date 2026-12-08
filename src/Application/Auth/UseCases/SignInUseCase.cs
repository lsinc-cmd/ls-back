using System.Text;
using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Domain.Auth;

namespace LsBack.Application.Auth.UseCases;

public sealed class SignInUseCase
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenGenerator _accessTokenGenerator;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly TimeProvider _timeProvider;
    private readonly TokenPolicy _policy;

    public SignInUseCase(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAccessTokenGenerator accessTokenGenerator,
        IRefreshTokenGenerator refreshTokenGenerator,
        TimeProvider timeProvider,
        TokenPolicy policy)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _accessTokenGenerator = accessTokenGenerator;
        _refreshTokenGenerator = refreshTokenGenerator;
        _timeProvider = timeProvider;
        _policy = policy;
    }

    public async Task<SignInResult> ExecuteAsync(SignInCommand command, CancellationToken ct)
    {
        var errors = Validate(command);

        if (errors is not null)
        {
            return new SignInResult(SignInStatus.ValidationError, Errors: new ValidationErrors(errors));
        }

        var email = EmailNormalizer.Normalize(command.Email);
        var user = await _users.FindByEmailAsync(email, ct);

        if (user is null)
        {
            _passwordHasher.Verify(command.Password, _passwordHasher.DummyHash);

            return new SignInResult(SignInStatus.InvalidCredentials);
        }

        if (!_passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            return new SignInResult(SignInStatus.InvalidCredentials);
        }

        if (user.EmailVerifiedAt is null)
        {
            return new SignInResult(SignInStatus.EmailNotVerified);
        }

        var now = _timeProvider.GetUtcNow();

        var tokens = await _unitOfWork.ExecuteAsync(async token =>
        {
            var accessToken = _accessTokenGenerator.Generate(user);
            var rawToken = _refreshTokenGenerator.Generate();
            var refreshToken = RefreshToken.Create(
                user.Id, _refreshTokenGenerator.Hash(rawToken), now, _policy.RefreshTokenLifetime);

            await _refreshTokens.AddAsync(refreshToken, token);

            return new AuthTokens(
                accessToken.Value,
                rawToken,
                Math.Max(0, (int)(accessToken.ExpiresAt - now).TotalSeconds));
        }, ct);

        return new SignInResult(SignInStatus.Succeeded, tokens);
    }

    private static Dictionary<string, string[]>? Validate(SignInCommand command)
    {
        var fields = new Dictionary<string, string[]>();

        if (!EmailNormalizer.IsValid(command.Email))
        {
            fields["email"] = ["A valid e-mail is required."];
        }

        if (string.IsNullOrEmpty(command.Password)
            || Encoding.UTF8.GetByteCount(command.Password) > 72)
        {
            fields["password"] = ["Password is required and must not exceed 72 UTF-8 bytes."];
        }

        return fields.Count == 0 ? null : fields;
    }
}
