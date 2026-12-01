using LsBack.Infrastructure.Postgres.Configuration;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LsBack.UnitTests.Configuration;

public class DatabaseUrlParserTests
{
    private static IConfiguration BuildConfiguration(string? databaseUrl)
    {
        var values = new Dictionary<string, string?>();

        if (databaseUrl is not null)
        {
            values["DATABASE_URL"] = databaseUrl;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }

    [Fact]
    public void Parse_builds_connection_string_from_postgres_uri()
    {
        var connectionString = DatabaseUrlParser.Parse("postgres://user:pass@localhost:5432/db");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal("localhost", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("db", builder.Database);
        Assert.Equal("user", builder.Username);
        Assert.Equal("pass", builder.Password);
        Assert.Equal(SslMode.Prefer, builder.SslMode);
    }

    [Fact]
    public void Parse_ignores_unknown_query_keys()
    {
        var connectionString = DatabaseUrlParser.Parse(
            "postgres://localhost:5432/db?sslmode=require&connect_timeout=10");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal("localhost", builder.Host);
        Assert.Equal("db", builder.Database);
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.DoesNotContain("connect_timeout", connectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("verify-ca", SslMode.VerifyCA)]
    [InlineData("verify-full", SslMode.VerifyFull)]
    public void Parse_accepts_libpq_ssl_mode_spellings(string sslMode, SslMode expected)
    {
        var connectionString = DatabaseUrlParser.Parse(
            $"postgres://localhost:5432/db?sslmode={sslMode}");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal(expected, builder.SslMode);
    }

    [Fact]
    public void Parse_decodes_user_info_and_applies_ssl_mode()
    {
        var connectionString = DatabaseUrlParser.Parse(
            "postgresql://user:p%40ss%3Aword@db.example.com:6543/app?sslmode=require");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal("db.example.com", builder.Host);
        Assert.Equal(6543, builder.Port);
        Assert.Equal("app", builder.Database);
        Assert.Equal("user", builder.Username);
        Assert.Equal("p@ss:word", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void Parse_defaults_port_when_uri_has_no_port()
    {
        var connectionString = DatabaseUrlParser.Parse("postgres://localhost/db");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal(5432, builder.Port);
        Assert.Equal("db", builder.Database);
    }

    [Fact]
    public void Parse_returns_unchanged_key_value_string()
    {
        const string keyValue = "Host=localhost;Database=db;Username=u;Password=p";

        var connectionString = DatabaseUrlParser.Parse(keyValue);

        Assert.Equal(keyValue, connectionString);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public void Parse_throws_argument_exception_for_empty_or_whitespace_input(string databaseUrl)
    {
        Assert.Throws<ArgumentException>(() => DatabaseUrlParser.Parse(databaseUrl));
    }

    [Fact]
    public void AddPostgres_throws_when_database_url_is_missing()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddPostgres(BuildConfiguration(databaseUrl: null)));

        Assert.Equal("DATABASE_URL is not configured.", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void AddPostgres_throws_when_database_url_is_blank(string databaseUrl)
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddPostgres(BuildConfiguration(databaseUrl)));

        Assert.Equal("DATABASE_URL is not configured.", exception.Message);
    }

    [Theory]
    [InlineData("not a connection string")]
    [InlineData("postgres://host:abc/db")]
    public void AddPostgres_throws_when_database_url_is_malformed(string databaseUrl)
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddPostgres(BuildConfiguration(databaseUrl)));

        Assert.Equal("DATABASE_URL is not a valid PostgreSQL connection URL.", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void AddPostgres_registers_db_context_using_parsed_connection_string()
    {
        using var contextScope = new DbContextScope(BuildConfiguration("postgres://localhost:5432/test"));

        var builder = new NpgsqlConnectionStringBuilder(contextScope.DbContext.Database.GetConnectionString());

        Assert.Equal("localhost", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("test", builder.Database);
    }

    [Fact]
    public void AddPostgres_configures_infrastructure_postgres_migrations_assembly()
    {
        using var contextScope = new DbContextScope(BuildConfiguration("postgres://localhost:5432/test"));

        var options = contextScope.DbContext.GetService<IDbContextOptions>();
        var relationalOptions = RelationalOptionsExtension.Extract(options);

        Assert.Equal(
            typeof(AppDbContext).Assembly.GetName().Name,
            relationalOptions.MigrationsAssembly);
    }

    private sealed class DbContextScope : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        public DbContextScope(IConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddPostgres(configuration);

            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateScope();
            DbContext = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
        }

        public AppDbContext DbContext { get; }

        public void Dispose()
        {
            _scope.Dispose();
            _provider.Dispose();
        }
    }
}
