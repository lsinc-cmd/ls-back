using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Users;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LsBack.Infrastructure.Postgres.Auth;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _dbContext;

    public UserRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken ct)
    {
        return _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Email == email, ct);
    }

    public Task<User?> FindByEmailForUpdateAsync(string email, CancellationToken ct)
    {
        return _dbContext.Users
            .FromSqlInterpolated($"SELECT * FROM users WHERE email = {email} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    public Task<User?> FindByIdAsync(Guid id, CancellationToken ct)
    {
        return _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == id, ct);
    }

    public async Task AddAsync(User user, CancellationToken ct)
    {
        await _dbContext.Users.AddAsync(user, ct);
    }
}
