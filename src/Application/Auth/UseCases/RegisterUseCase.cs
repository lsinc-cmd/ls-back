using System.Text;
using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Domain.Auth;
using LsBack.Domain.Users;

namespace LsBack.Application.Auth.UseCases;

public sealed class RegisterUseCase
{
    private readonly IUserRepository _users;
    private readonly IEmailVerificationCodeRepository _codes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IVerificationCodeGenerator _codeGenerator;
    private readonly IVerificationCodeHasher _codeHasher;
    private readonly IEmailSender _emailSender;
    private readonly TimeProvider _timeProvider;
    private readonly VerificationPolicy _policy;

    public RegisterUseCase(
        IUserRepository users,
        IEmailVerificationCodeRepository codes,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IVerificationCodeGenerator codeGenerator,
        IVerificationCodeHasher codeHasher,
        IEmailSender emailSender,
        TimeProvider timeProvider,
        VerificationPolicy policy)
    {
        _users = users;
        _codes = codes;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _codeGenerator = codeGenerator;
        _codeHasher = codeHasher;
        _emailSender = emailSender;
        _timeProvider = timeProvider;
        _policy = policy;
    }

    public async Task<RegisterResult> ExecuteAsync(RegisterCommand command, CancellationToken ct)
    {
        var errors = Validate(command);

        if (errors is not null)
        {
            return new RegisterResult(RegisterStatus.ValidationError, new ValidationErrors(errors));
        }

        var email = EmailNormalizer.Normalize(command.Email);
        var name = command.Name.Trim();
        var now = _timeProvider.GetUtcNow();
        var passwordHash = _passwordHasher.Hash(command.Password);

        PendingEmail? pending;

        try
        {
            pending = await _unitOfWork.ExecuteAsync<PendingEmail?>(async token =>
            {
                var existing = await _users.FindByEmailAsync(email, token);

                if (existing is not null)
                {
                    return null;
                }

                var user = User.Create(name, email, passwordHash, now);
                await _users.AddAsync(user, token);

                var rawCode = _codeGenerator.Generate();
                var code = EmailVerificationCode.Create(
                    user.Id, _codeHasher.Hash(rawCode), now, _policy.CodeLifetime);
                await _codes.AddAsync(code, token);

                return new PendingEmail(user.Email, user.Name, rawCode, code.ExpiresAt);
            }, ct);
        }
        catch (DuplicateEmailException)
        {
            pending = null;
        }

        if (pending is not null)
        {
            await _emailSender.TrySendEmailVerificationCodeAsync(
                pending.Email, pending.Name, pending.Code, pending.ExpiresAt, ct);
        }

        return new RegisterResult(RegisterStatus.Accepted);
    }

    private static Dictionary<string, string[]>? Validate(RegisterCommand command)
    {
        var fields = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            fields["name"] = ["Name is required."];
        }
        else if (command.Name.Trim().Length > 200)
        {
            fields["name"] = ["Name must be at most 200 characters."];
        }

        if (!EmailNormalizer.IsValid(command.Email))
        {
            fields["email"] = ["A valid e-mail is required."];
        }
        else if (EmailNormalizer.Normalize(command.Email).Length > 320)
        {
            fields["email"] = ["E-mail must be at most 320 characters."];
        }

        if (command.Password is null
            || command.Password.Length < 10
            || Encoding.UTF8.GetByteCount(command.Password) > 72)
        {
            fields["password"] = ["Password must be at least 10 characters and at most 72 UTF-8 bytes."];
        }

        return fields.Count == 0 ? null : fields;
    }

    private sealed record PendingEmail(string Email, string Name, string Code, DateTimeOffset ExpiresAt);
}
