using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LsBack.Infrastructure.Postgres.Configuration;

public static class PostgresServiceCollectionExtensions
{
    public static IServiceCollection AddPostgres(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var databaseUrl = configuration["DATABASE_URL"];

        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            throw new InvalidOperationException("DATABASE_URL is not configured.");
        }

        var connectionString = PostgresConnectionStringFactory.FromDatabaseUrl(databaseUrl);

        services.AddDbContext<AppDbContext>(options => options.UseAppNpgsql(connectionString));

        return services;
    }
}
