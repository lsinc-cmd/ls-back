using LsBack.Application.Auth.Abstractions;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LsBack.Infrastructure.Postgres.Auth;

public sealed class EfUnitOfWork : IUnitOfWork
{
    private const string UniqueViolationSqlState = "23505";
    private const string EmailConstraintName = "ux_users_email";

    private readonly AppDbContext _dbContext;

    public EfUnitOfWork(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            var result = await action(ct);

            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return result;
        }
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _dbContext.ChangeTracker.Clear();
            throw new DuplicateEmailException();
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private static bool IsDuplicateEmail(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgresException
            && postgresException.SqlState == UniqueViolationSqlState
            && postgresException.ConstraintName == EmailConstraintName;
    }
}
