using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Domain.Auth;

namespace LsBack.Application.Auth.UseCases;

public sealed class ResendEmailValidationCodeUseCase
{
    private readonly IUserRepository _users;
    private readonly IEmailVerificationCodeRepository _codes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IVerificationCodeGenerator _codeGenerator;
    private readonly IVerificationCodeHasher _codeHasher;
    private readonly IEmailSender _emailSender;
    private readonly TimeProvider _timeProvider;
    private readonly VerificationPolicy _policy;

    public ResendEmailValidationCodeUseCase(
        IUserRepository users,
        IEmailVerificationCodeRepository codes,
        IUnitOfWork unitOfWork,
        IVerificationCodeGenerator codeGenerator,
        IVerificationCodeHasher codeHasher,
        IEmailSender emailSender,
        TimeProvider timeProvider,
        VerificationPolicy policy)
    {
        _users = users;
        _codes = codes;
        _unitOfWork = unitOfWork;
        _codeGenerator = codeGenerator;
        _codeHasher = codeHasher;
        _emailSender = emailSender;
        _timeProvider = timeProvider;
        _policy = policy;
    }

    public async Task<ResendEmailValidationCodeResult> ExecuteAsync(
        ResendEmailValidationCodeCommand command, CancellationToken ct)
    {
        var errors = Validate(command);

        if (errors is not null)
        {
            return new ResendEmailValidationCodeResult(ResendStatus.ValidationError, new ValidationErrors(errors));
        }

        var email = EmailNormalizer.Normalize(command.Email);
        var now = _timeProvider.GetUtcNow();

        var pending = await _unitOfWork.ExecuteAsync<PendingEmail?>(async token =>
        {
            var user = await _users.FindByEmailForUpdateAsync(email, token);

            if (user is null || user.EmailVerifiedAt is not null)
            {
                return null;
            }

            var latest = await _codes.GetLatestActiveCreatedAtAsync(user.Id, token);

            if (latest is not null && latest > now - _policy.ResendCooldown)
            {
                return null;
            }

            var createdSince = await _codes.CountCreatedSinceAsync(
                user.Id, now - TimeSpan.FromHours(1), token);

            if (createdSince >= _policy.MaxCodesPerHour)
            {
                return null;
            }

            await _codes.SupersedeActiveAsync(user.Id, now, token);

            var rawCode = _codeGenerator.Generate();
            var code = EmailVerificationCode.Create(
                user.Id, _codeHasher.Hash(rawCode), now, _policy.CodeLifetime);
            await _codes.AddAsync(code, token);

            return new PendingEmail(user.Email, user.Name, rawCode, code.ExpiresAt);
        }, ct);

        if (pending is not null)
        {
            await _emailSender.TrySendEmailVerificationCodeAsync(
                pending.Email, pending.Name, pending.Code, pending.ExpiresAt, ct);
        }

        return new ResendEmailValidationCodeResult(ResendStatus.Accepted);
    }

    private static Dictionary<string, string[]>? Validate(ResendEmailValidationCodeCommand command)
    {
        if (EmailNormalizer.IsValid(command.Email))
        {
            return null;
        }

        return new Dictionary<string, string[]>
        {
            ["email"] = ["A valid e-mail is required."]
        };
    }

    private sealed record PendingEmail(string Email, string Name, string Code, DateTimeOffset ExpiresAt);
}
