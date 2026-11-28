using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Infrastructure.Data;
using BookingHub.Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BookingHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? rawConnectionString = ResolveConnectionString(configuration);
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException(
                "Database connection string was not found. Configure 'ConnectionStrings:DefaultConnection', 'DATABASE_URL', 'DATABASE_PRIVATE_URL', or PGHOST/PGDATABASE/PGUSER/PGPASSWORD.");
        }

        string connectionString = NormalizePostgresConnectionString(rawConnectionString);

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsqlOptions => npgsqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IHotelRepository, HotelRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IRoomInventoryRepository, RoomInventoryRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    private static string? ResolveConnectionString(IConfiguration configuration)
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

    public static string NormalizePostgresConnectionString(string raw)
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
