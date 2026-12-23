using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Auth;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly List<RefreshToken> _tokens = [];

    public IReadOnlyList<RefreshToken> Tokens => _tokens;

    public void Seed(RefreshToken token)
    {
        _tokens.Add(token);
    }

    public Task<RefreshToken?> FindByHashForUpdateAsync(string tokenHash, CancellationToken ct)
    {
        var token = _tokens.LastOrDefault(candidate => candidate.TokenHash == tokenHash);

        return Task.FromResult(token);
    }

    public Task AddAsync(RefreshToken token, CancellationToken ct)
    {
        _tokens.Add(token);

        return Task.CompletedTask;
    }

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var token in _tokens.Where(
            candidate => candidate.UserId == userId && candidate.RevokedAt is null))
        {
            token.Revoke(now);
        }

        return Task.CompletedTask;
    }
}
