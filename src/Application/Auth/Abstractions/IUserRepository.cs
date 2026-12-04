using LsBack.Domain.Users;

namespace LsBack.Application.Auth.Abstractions;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);

    Task<User?> FindByEmailForUpdateAsync(string email, CancellationToken ct);

    Task<User?> FindByIdAsync(Guid id, CancellationToken ct);

    Task AddAsync(User user, CancellationToken ct);
}
