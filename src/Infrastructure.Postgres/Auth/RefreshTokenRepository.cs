using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Auth;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LsBack.Infrastructure.Postgres.Auth;

public sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AppDbContext _dbContext;

    public RefreshTokenRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<RefreshToken?> FindByHashForUpdateAsync(string tokenHash, CancellationToken ct)
    {
        return _dbContext.RefreshTokens
            .FromSqlInterpolated($"SELECT * FROM refresh_tokens WHERE token_hash = {tokenHash} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    public async Task AddAsync(RefreshToken token, CancellationToken ct)
    {
        await _dbContext.RefreshTokens.AddAsync(token, ct);
    }

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        return _dbContext.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevokedAt, now),
                ct);
    }
}
