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
        string? rawConnectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            rawConnectionString = configuration["DATABASE_URL"];
        }

        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            rawConnectionString = Environment.GetEnvironmentVariable("DATABASE_URL");
        }

        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException(
                "Database connection string was not found. Configure 'ConnectionStrings:DefaultConnection' or 'DATABASE_URL'.");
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
