using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;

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

    [Fact]
    public void CreateDbContext_parses_postgres_uri()
    {
        var factory = new AppDbContextFactory(() => "postgres://localhost:5432/test");

        using var dbContext = factory.CreateDbContext(Array.Empty<string>());

        Assert.Equal("Host=localhost;Port=5432;Database=test", dbContext.Database.GetConnectionString());
    }
}
