using LsBack.Application.Auth.Abstractions;
using LsBack.Domain.Users;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeUserRepository : IUserRepository
{
    private readonly List<User> _users = [];

    public IReadOnlyList<User> Users => _users;

    public bool ThrowDuplicateOnAdd { get; set; }

    public void Seed(User user)
    {
        _users.Add(user);
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken ct)
    {
        return Task.FromResult(FindByEmail(email));
    }

    public Task<User?> FindByEmailForUpdateAsync(string email, CancellationToken ct)
    {
        return Task.FromResult(FindByEmail(email));
    }

    public Task<User?> FindByIdAsync(Guid id, CancellationToken ct)
    {
        return Task.FromResult(_users.SingleOrDefault(user => user.Id == id));
    }

    public Task AddAsync(User user, CancellationToken ct)
    {
        if (ThrowDuplicateOnAdd || FindByEmail(user.Email) is not null)
        {
            throw new DuplicateEmailException();
        }

        _users.Add(user);

        return Task.CompletedTask;
    }

    private User? FindByEmail(string email)
    {
        return _users.SingleOrDefault(
            user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase));
    }
}
