using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Auth;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LsBack.Infrastructure.Postgres.Auth;

public sealed class EmailVerificationCodeRepository : IEmailVerificationCodeRepository
{
    private readonly AppDbContext _dbContext;

    public EmailVerificationCodeRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<EmailVerificationCode?> FindActiveForUpdateAsync(Guid userId, CancellationToken ct)
    {
        return _dbContext.EmailVerificationCodes
            .FromSqlInterpolated(
                $"SELECT * FROM email_verification_codes WHERE user_id = {userId} AND status = 'active' FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    public Task<DateTimeOffset?> GetLatestActiveCreatedAtAsync(Guid userId, CancellationToken ct)
    {
        return _dbContext.EmailVerificationCodes
            .Where(code => code.UserId == userId && code.Status == VerificationCodeStatus.Active)
            .OrderByDescending(code => code.CreatedAt)
            .Select(code => (DateTimeOffset?)code.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct)
    {
        return _dbContext.EmailVerificationCodes
            .CountAsync(code => code.UserId == userId && code.CreatedAt >= since, ct);
    }

    public Task SupersedeActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        return _dbContext.EmailVerificationCodes
            .Where(code => code.UserId == userId && code.Status == VerificationCodeStatus.Active)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(code => code.Status, VerificationCodeStatus.Superseded),
                ct);
    }

    public async Task AddAsync(EmailVerificationCode code, CancellationToken ct)
    {
        await _dbContext.EmailVerificationCodes.AddAsync(code, ct);
    }
}
