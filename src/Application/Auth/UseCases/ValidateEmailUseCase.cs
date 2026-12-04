using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;

namespace LsBack.Application.Auth.UseCases;

public sealed class ValidateEmailUseCase
{
    private readonly IUserRepository _users;
    private readonly IEmailVerificationCodeRepository _codes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IVerificationCodeHasher _codeHasher;
    private readonly TimeProvider _timeProvider;
    private readonly VerificationPolicy _policy;

    public ValidateEmailUseCase(
        IUserRepository users,
        IEmailVerificationCodeRepository codes,
        IUnitOfWork unitOfWork,
        IVerificationCodeHasher codeHasher,
        TimeProvider timeProvider,
        VerificationPolicy policy)
    {
        _users = users;
        _codes = codes;
        _unitOfWork = unitOfWork;
        _codeHasher = codeHasher;
        _timeProvider = timeProvider;
        _policy = policy;
    }

    public async Task<ValidateEmailResult> ExecuteAsync(
        ValidateEmailCommand command, CancellationToken ct)
    {
        var errors = Validate(command);

        if (errors is not null)
        {
            return new ValidateEmailResult(ValidateEmailStatus.ValidationError, new ValidationErrors(errors));
        }

        var email = EmailNormalizer.Normalize(command.Email);
        var now = _timeProvider.GetUtcNow();

        var status = await _unitOfWork.ExecuteAsync(async token =>
        {
            var user = await _users.FindByEmailForUpdateAsync(email, token);

            if (user is null)
            {
                return ValidateEmailStatus.InvalidCode;
            }

            if (user.EmailVerifiedAt is not null)
            {
                return ValidateEmailStatus.Verified;
            }

            var code = await _codes.FindActiveForUpdateAsync(user.Id, token);

            if (code is null || !code.IsActive(now) || code.Attempts >= _policy.MaxAttempts)
            {
                return ValidateEmailStatus.InvalidCode;
            }

            code.RegisterFailedAttempt();

            if (!_codeHasher.Verify(command.Code, code.CodeHash))
            {
                return ValidateEmailStatus.InvalidCode;
            }

            code.MarkUsed(now);
            user.MarkEmailVerified(now);

            return ValidateEmailStatus.Verified;
        }, ct);

        return new ValidateEmailResult(status);
    }

    private static Dictionary<string, string[]>? Validate(ValidateEmailCommand command)
    {
        var fields = new Dictionary<string, string[]>();

        if (!EmailNormalizer.IsValid(command.Email))
        {
            fields["email"] = ["A valid e-mail is required."];
        }

        if (command.Code is null || command.Code.Length != 6 || !command.Code.All(char.IsAsciiDigit))
        {
            fields["code"] = ["Code must be exactly 6 digits."];
        }

        return fields.Count == 0 ? null : fields;
    }
}
