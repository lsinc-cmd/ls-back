using LsBack.Application.Auth.Abstractions;
using Microsoft.Extensions.Logging;

namespace LsBack.Infrastructure.Client.Email;

public sealed class DevelopmentEmailSender : IEmailSender
{
    private readonly ILogger<DevelopmentEmailSender> _logger;

    public DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger)
    {
        _logger = logger;
    }

    public Task<bool> TrySendEmailVerificationCodeAsync(
        string email, string name, string code, DateTimeOffset expiresAt, CancellationToken ct)
    {
        _logger.LogInformation(
            "DEVELOPMENT E-MAIL — to: {Email}, code: {Code}, expires: {ExpiresAt}",
            email,
            code,
            expiresAt);

        return Task.FromResult(true);
    }
}
