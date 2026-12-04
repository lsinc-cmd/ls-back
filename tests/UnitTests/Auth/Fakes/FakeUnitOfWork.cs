using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Executions { get; private set; }

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        Executions++;

        return await action(ct);
    }
}
