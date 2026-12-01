using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace LsBack.Infrastructure.Postgres.Persistence;

internal static class AppDbContextOptionsExtensions
{
    public static DbContextOptionsBuilder UseAppNpgsql(
        this DbContextOptionsBuilder optionsBuilder,
        string connectionString)
    {
        return optionsBuilder.UseNpgsql(connectionString, ConfigureMigrationsAssembly);
    }

    public static DbContextOptionsBuilder<TContext> UseAppNpgsql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        string connectionString)
        where TContext : DbContext
    {
        return optionsBuilder.UseNpgsql(connectionString, ConfigureMigrationsAssembly);
    }

    private static void ConfigureMigrationsAssembly(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.GetName().Name);
    }
}
