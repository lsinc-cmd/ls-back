using System.Collections.Concurrent;
using LsBack.Application.Auth.Abstractions;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace LsBack.FunctionalTests;

public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string JwtSecret = "functional-tests-jwt-secret-0123456789abcdef";
    private const string CodePepper = "functional-tests-code-pepper-0123456789abcdef";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("lsback_functional_tests")
        .Build();

    public CapturingEmailSender Emails { get; } = new();

    public ManualTimeProvider Time { get; } = new();

    private Dictionary<string, string?> Settings => new()
    {
        ["DATABASE_URL"] = _container.GetConnectionString(),
        ["Jwt:Issuer"] = "lsback-functional-tests",
        ["Jwt:Audience"] = "lsback-functional-tests",
        ["Jwt:Secret"] = JwtSecret,
        ["Jwt:AccessTokenMinutes"] = "15",
        ["Jwt:RefreshTokenDays"] = "30",
        ["Verification:CodePepper"] = CodePepper,
        ["Verification:CodeLifetimeMinutes"] = "15",
        ["Verification:ResendCooldownSeconds"] = "1",
        ["Verification:MaxCodesPerHour"] = "5",
        ["Verification:MaxAttempts"] = "5",
        ["RateLimit:ResendPerMinutePerIp"] = "10"
    };

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        foreach (var (key, value) in Settings)
        {
            Environment.SetEnvironmentVariable(ToEnvironmentVariable(key), value);
        }

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();

        foreach (var key in Settings.Keys)
        {
            Environment.SetEnvironmentVariable(ToEnvironmentVariable(key), null);
        }

        await _container.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(Settings);
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }

    private AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        return new AppDbContext(options);
    }

    private static string ToEnvironmentVariable(string configurationKey)
    {
        return configurationKey.Replace(":", "__", StringComparison.Ordinal);
    }
}

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _codes =
        new(StringComparer.OrdinalIgnoreCase);

    public Task<bool> TrySendEmailVerificationCodeAsync(
        string email, string name, string code, DateTimeOffset expiresAt, CancellationToken ct)
    {
        _codes.GetOrAdd(email, _ => new ConcurrentQueue<string>()).Enqueue(code);

        return Task.FromResult(true);
    }

    public IReadOnlyList<string> CodesFor(string email)
    {
        return _codes.TryGetValue(email, out var codes) ? codes.ToArray() : [];
    }

    public int CountFor(string email)
    {
        return CodesFor(email).Count;
    }

    public string? LatestCodeFor(string email)
    {
        var codes = CodesFor(email);

        return codes.Count == 0 ? null : codes[^1];
    }
}

public sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _lock = new();
    private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _utcNow;
        }
    }

    public void Advance(TimeSpan by)
    {
        lock (_lock)
        {
            _utcNow += by;
        }
    }
}

[CollectionDefinition(Name)]
public sealed class AuthApiCollection : ICollectionFixture<AuthApiFactory>
{
    public const string Name = "auth-api";
}
