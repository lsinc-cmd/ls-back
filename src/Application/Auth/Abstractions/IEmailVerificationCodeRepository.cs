using LsBack.Domain.Auth;

namespace LsBack.Application.Auth.Abstractions;

public interface IEmailVerificationCodeRepository
{
    Task<EmailVerificationCode?> FindActiveForUpdateAsync(Guid userId, CancellationToken ct);

    Task<DateTimeOffset?> GetLatestActiveCreatedAtAsync(Guid userId, CancellationToken ct);

    Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct);

    Task SupersedeActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    Task AddAsync(EmailVerificationCode code, CancellationToken ct);
}
