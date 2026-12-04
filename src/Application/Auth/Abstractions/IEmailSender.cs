namespace LsBack.Application.Auth.Abstractions;

public interface IEmailSender
{
    Task<bool> TrySendEmailVerificationCodeAsync(
        string email, string name, string code, DateTimeOffset expiresAt, CancellationToken ct);
}
