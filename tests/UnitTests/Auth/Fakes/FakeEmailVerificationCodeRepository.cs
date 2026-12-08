using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Auth;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeEmailVerificationCodeRepository : IEmailVerificationCodeRepository
{
    private readonly List<EmailVerificationCode> _codes = [];

    public IReadOnlyList<EmailVerificationCode> Codes => _codes;

    public void Seed(EmailVerificationCode code)
    {
        _codes.Add(code);
    }

    public Task<EmailVerificationCode?> FindActiveForUpdateAsync(Guid userId, CancellationToken ct)
    {
        var code = _codes.LastOrDefault(
            candidate => candidate.UserId == userId && candidate.Status == VerificationCodeStatus.Active);

        return Task.FromResult(code);
    }

    public Task<DateTimeOffset?> GetLatestActiveCreatedAtAsync(Guid userId, CancellationToken ct)
    {
        var latest = _codes
            .Where(code => code.UserId == userId && code.Status == VerificationCodeStatus.Active)
            .Select(code => (DateTimeOffset?)code.CreatedAt)
            .Max();

        return Task.FromResult(latest);
    }

    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct)
    {
        var count = _codes.Count(code => code.UserId == userId && code.CreatedAt >= since);

        return Task.FromResult(count);
    }

    public Task SupersedeActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var code in _codes.Where(
            candidate => candidate.UserId == userId && candidate.Status == VerificationCodeStatus.Active))
        {
            code.Supersede();
        }

        return Task.CompletedTask;
    }

    public Task AddAsync(EmailVerificationCode code, CancellationToken ct)
    {
        _codes.Add(code);

        return Task.CompletedTask;
    }
}
