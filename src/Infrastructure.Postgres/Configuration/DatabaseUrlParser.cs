using Npgsql;

namespace LsBack.Infrastructure.Postgres.Configuration;

public static class DatabaseUrlParser
{
    private const int DefaultPort = 5432;

    public static string Parse(string databaseUrl)
    {
        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            throw new ArgumentException("Database URL must not be empty or whitespace.", nameof(databaseUrl));
        }

        if (!TryReadPostgresUri(databaseUrl, out var uri))
        {
            return databaseUrl;
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : DefaultPort,
            Database = uri.AbsolutePath.TrimStart('/'),
        };

        ApplyUserInfo(builder, uri.UserInfo);
        ApplyQueryOptions(builder, uri.Query);

        return builder.ConnectionString;
    }

    private static bool TryReadPostgresUri(string databaseUrl, out Uri uri)
    {
        if (!Uri.TryCreate(databaseUrl.Trim(), UriKind.Absolute, out var candidate))
        {
            uri = null!;
            return false;
        }

        if (!string.Equals(candidate.Scheme, "postgres", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(candidate.Scheme, "postgresql", StringComparison.OrdinalIgnoreCase))
        {
            uri = null!;
            return false;
        }

        uri = candidate;
        return true;
    }

    private static void ApplyUserInfo(NpgsqlConnectionStringBuilder builder, string userInfo)
    {
        var parts = userInfo.Split(':', 2);

        if (string.IsNullOrEmpty(parts[0]))
        {
            return;
        }

        builder.Username = Uri.UnescapeDataString(parts[0]);

        if (parts.Length == 2)
        {
            builder.Password = Uri.UnescapeDataString(parts[1]);
        }
    }

    private static void ApplyQueryOptions(NpgsqlConnectionStringBuilder builder, string query)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);

            if (parts.Length != 2 || !string.Equals(parts[0], "sslmode", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var sslMode = Uri.UnescapeDataString(parts[1]).Replace("-", string.Empty, StringComparison.Ordinal);

            builder.SslMode = Enum.Parse<SslMode>(sslMode, ignoreCase: true);
        }
    }
}
