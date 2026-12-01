using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LsBack.UnitTests.Persistence;

public class AppDbContextFactoryTests
{
    [Fact]
    public void CreateDbContext_throws_when_database_url_is_missing()
    {
        var factory = new AppDbContextFactory(() => null);

        var exception = Assert.Throws<InvalidOperationException>(
            () => factory.CreateDbContext(Array.Empty<string>()));

        Assert.Contains("DATABASE_URL", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateDbContext_throws_when_database_url_is_blank(string databaseUrl)
    {
        var factory = new AppDbContextFactory(() => databaseUrl);

        var exception = Assert.Throws<InvalidOperationException>(
            () => factory.CreateDbContext(Array.Empty<string>()));

        Assert.Contains("DATABASE_URL", exception.Message);
    }

    [Theory]
    [InlineData("not a connection string")]
    [InlineData("postgres://host:abc/db")]
    public void CreateDbContext_throws_when_database_url_is_malformed(string databaseUrl)
    {
        var factory = new AppDbContextFactory(() => databaseUrl);

        var exception = Assert.Throws<InvalidOperationException>(
            () => factory.CreateDbContext(Array.Empty<string>()));

        Assert.Equal("DATABASE_URL is not a valid PostgreSQL connection URL.", exception.Message);
    }

    [Fact]
    public void CreateDbContext_parses_postgres_uri()
    {
        var factory = new AppDbContextFactory(() => "postgres://localhost:5432/test");

        using var dbContext = factory.CreateDbContext(Array.Empty<string>());

        var builder = new NpgsqlConnectionStringBuilder(dbContext.Database.GetConnectionString());

        Assert.Equal("localhost", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("test", builder.Database);
    }
}
