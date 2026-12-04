using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed record SentEmail(string Email, string Name, string Code, DateTimeOffset ExpiresAt);

public sealed class FakeEmailSender : IEmailSender
{
    public List<SentEmail> Sent { get; } = [];

    public bool Result { get; set; } = true;

    public Task<bool> TrySendEmailVerificationCodeAsync(
        string email, string name, string code, DateTimeOffset expiresAt, CancellationToken ct)
    {
        Sent.Add(new SentEmail(email, name, code, expiresAt));

        return Task.FromResult(Result);
    }
}
