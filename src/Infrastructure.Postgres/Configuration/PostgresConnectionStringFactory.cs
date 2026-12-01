using Npgsql;

namespace LsBack.Infrastructure.Postgres.Configuration;

internal static class PostgresConnectionStringFactory
{
    public static string FromDatabaseUrl(string databaseUrl)
    {
        try
        {
            return new NpgsqlConnectionStringBuilder(DatabaseUrlParser.Parse(databaseUrl)).ConnectionString;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            throw new InvalidOperationException(
                "DATABASE_URL is not a valid PostgreSQL connection URL.",
                exception);
        }
    }
}
