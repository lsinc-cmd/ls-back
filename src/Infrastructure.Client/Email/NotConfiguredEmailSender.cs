using LsBack.Application.Auth.Abstractions;
using Microsoft.Extensions.Logging;

namespace LsBack.Infrastructure.Client.Email;

public sealed class NotConfiguredEmailSender : IEmailSender
{
    private readonly ILogger<NotConfiguredEmailSender> _logger;

    public NotConfiguredEmailSender(ILogger<NotConfiguredEmailSender> logger)
    {
        _logger = logger;
    }

    public Task<bool> TrySendEmailVerificationCodeAsync(
        string email, string name, string code, DateTimeOffset expiresAt, CancellationToken ct)
    {
        _logger.LogError(
            "E-mail provider is not configured. The verification code for {Email} was not sent.",
            email);

        return Task.FromResult(false);
    }
}
