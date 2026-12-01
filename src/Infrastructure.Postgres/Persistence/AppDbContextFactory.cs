using LsBack.Infrastructure.Postgres.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LsBack.Infrastructure.Postgres.Persistence;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private readonly Func<string?> _databaseUrlProvider;

    public AppDbContextFactory()
        : this(() => Environment.GetEnvironmentVariable("DATABASE_URL"))
    {
    }

    internal AppDbContextFactory(Func<string?> databaseUrlProvider)
    {
        _databaseUrlProvider = databaseUrlProvider;
    }

    public AppDbContext CreateDbContext(string[] args)
    {
        var databaseUrl = _databaseUrlProvider();

        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            throw new InvalidOperationException(
                "DATABASE_URL is not configured. Set it before running EF Core commands, for example by loading the local .env file.");
        }

        var connectionString = DatabaseUrlParser.Parse(databaseUrl);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.GetName().Name))
            .Options;

        return new AppDbContext(options);
    }
}
