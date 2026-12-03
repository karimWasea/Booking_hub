using Microsoft.Extensions.Configuration;
using Npgsql;

namespace BookingHub.BuildingBlocks.Infrastructure.Persistence;

public static class ConnectionStringResolver
{
    public static string RequirePostgres(IConfiguration configuration)
    {
        string? rawConnectionString = ResolvePostgres(configuration);
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException(
                "Database connection string was not found. Configure 'ConnectionStrings:DefaultConnection', 'DATABASE_URL', 'DATABASE_PRIVATE_URL', or PGHOST/PGDATABASE/PGUSER/PGPASSWORD.");
        }

        return NormalizePostgres(rawConnectionString);
    }

    public static string? ResolveRedis(IConfiguration configuration)
    {
        string?[] candidates =
        [
            configuration.GetConnectionString("Redis"),
            configuration["REDIS_URL"],
            Environment.GetEnvironmentVariable("REDIS_URL"),
            configuration["REDIS_PRIVATE_URL"],
            Environment.GetEnvironmentVariable("REDIS_PRIVATE_URL")
        ];

        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static string NormalizeRedis(string raw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raw);

        string trimmed = raw.Trim();
        bool isRedisScheme = trimmed.StartsWith("redis://", StringComparison.OrdinalIgnoreCase);
        bool isRedissScheme = trimmed.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase);

        if (!isRedisScheme && !isRedissScheme)
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new InvalidOperationException("Invalid Redis connection URI format.");
        }

        string host = uri.Host.Trim('[', ']');
        int port = uri.Port > 0 ? uri.Port : 6379;
        string endpoint = host.Contains(':') ? $"[{host}]:{port}" : $"{host}:{port}";

        List<string> parts = [endpoint];

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            int colonIndex = uri.UserInfo.IndexOf(':');
            if (colonIndex >= 0)
            {
                string user = Uri.UnescapeDataString(uri.UserInfo[..colonIndex]);
                string password = Uri.UnescapeDataString(uri.UserInfo[(colonIndex + 1)..]);

                if (!string.IsNullOrEmpty(user))
                {
                    parts.Add($"user={user}");
                }

                if (!string.IsNullOrEmpty(password))
                {
                    parts.Add($"password={password}");
                }
            }
            else
            {
                string password = Uri.UnescapeDataString(uri.UserInfo);
                if (!string.IsNullOrEmpty(password))
                {
                    parts.Add($"password={password}");
                }
            }
        }

        string dbSegment = uri.AbsolutePath.Trim('/');
        if (!string.IsNullOrEmpty(dbSegment) && int.TryParse(dbSegment, out int database) && database >= 0)
        {
            parts.Add($"defaultDatabase={database}");
        }

        if (isRedissScheme)
        {
            parts.Add("ssl=true");
        }

        parts.Add("abortConnect=false");

        return string.Join(',', parts);
    }

    public static string? ResolvePostgres(IConfiguration configuration)
    {
        string?[] candidates =
        [
            configuration.GetConnectionString("DefaultConnection"),
            configuration["DATABASE_URL"],
            Environment.GetEnvironmentVariable("DATABASE_URL"),
            configuration["DATABASE_PRIVATE_URL"],
            Environment.GetEnvironmentVariable("DATABASE_PRIVATE_URL"),
            configuration["DATABASE_PUBLIC_URL"],
            Environment.GetEnvironmentVariable("DATABASE_PUBLIC_URL"),
            configuration["POSTGRES_URL"],
            Environment.GetEnvironmentVariable("POSTGRES_URL")
        ];

        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        string? pgHost = configuration["PGHOST"] ?? Environment.GetEnvironmentVariable("PGHOST");
        string? pgDatabase = configuration["PGDATABASE"] ?? Environment.GetEnvironmentVariable("PGDATABASE");
        string? pgUser = configuration["PGUSER"] ?? Environment.GetEnvironmentVariable("PGUSER");
        string? pgPassword = configuration["PGPASSWORD"] ?? Environment.GetEnvironmentVariable("PGPASSWORD");
        string? pgPort = configuration["PGPORT"] ?? Environment.GetEnvironmentVariable("PGPORT");

        if (!string.IsNullOrWhiteSpace(pgHost) &&
            !string.IsNullOrWhiteSpace(pgDatabase) &&
            !string.IsNullOrWhiteSpace(pgUser))
        {
            NpgsqlConnectionStringBuilder builder = new()
            {
                Host = pgHost.Trim(),
                Database = pgDatabase.Trim(),
                Username = pgUser.Trim(),
                Password = pgPassword ?? string.Empty
            };

            if (int.TryParse(pgPort, out int parsedPort) && parsedPort > 0)
            {
                builder.Port = parsedPort;
            }

            return builder.ConnectionString;
        }

        return null;
    }

    public static string NormalizePostgres(string raw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raw);

        string trimmed = raw.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            throw new InvalidOperationException("Invalid PostgreSQL connection URI format.");
        }

        NpgsqlConnectionStringBuilder builder = new()
        {
            Host = uri.Host.Trim('[', ']'),
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        if (uri.Port > 0)
        {
            builder.Port = uri.Port;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            int colonIndex = uri.UserInfo.IndexOf(':');
            if (colonIndex >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..colonIndex]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(colonIndex + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            string query = uri.Query.TrimStart('?');
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eqIndex = pair.IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                string key = Uri.UnescapeDataString(pair[..eqIndex]).Trim();
                string value = Uri.UnescapeDataString(pair[(eqIndex + 1)..]).Trim();

                ApplyUriQueryOption(builder, key, value);
            }
        }

        return builder.ConnectionString;
    }

    private static void ApplyUriQueryOption(
        NpgsqlConnectionStringBuilder builder,
        string key,
        string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "sslmode":
            case "ssl mode":
                string normalizedSsl = value.Replace("-", string.Empty).Replace("_", string.Empty);
                if (Enum.TryParse<SslMode>(normalizedSsl, ignoreCase: true, out SslMode sslMode))
                {
                    builder.SslMode = sslMode;
                }

                break;

            case "connect_timeout":
                if (int.TryParse(value, out int timeoutSeconds))
                {
                    builder.Timeout = timeoutSeconds;
                }

                break;

            case "application_name":
                builder.ApplicationName = value;
                break;

            case "search_path":
                builder.SearchPath = value;
                break;

            case "channel_binding":
                if (Enum.TryParse<ChannelBinding>(value, ignoreCase: true, out ChannelBinding channelBinding))
                {
                    builder.ChannelBinding = channelBinding;
                }

                break;

            case "trust_server_certificate":
            case "trustservercertificate":
                if (bool.TryParse(value, out bool trustServerCertificate))
                {
                    builder["Trust Server Certificate"] = trustServerCertificate;
                }

                break;

            default:
                if (builder.ContainsKey(key))
                {
                    builder[key] = value;
                }

                break;
        }
    }
}
