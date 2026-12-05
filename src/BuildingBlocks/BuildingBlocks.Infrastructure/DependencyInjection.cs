using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Infrastructure.Caching;
using BookingHub.BuildingBlocks.Infrastructure.Messaging;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.BuildingBlocks.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBuildingBlocksInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IUnitOfWorkResolver, KeyedUnitOfWorkResolver>();
        services.AddScoped<IEventBus, InMemoryEventBus>();
        services.AddSingleton<ICacheInvalidator, HybridCacheInvalidator>();
        services.AddScoped<TenantSaveChangesInterceptor>();
        services.AddScoped<TenantRlsConnectionInterceptor>();

        string? rawRedisConnectionString = ConnectionStringResolver.ResolveRedis(configuration);
        if (!string.IsNullOrWhiteSpace(rawRedisConnectionString))
        {
            string normalizedRedis = ConnectionStringResolver.NormalizeRedis(rawRedisConnectionString);
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = normalizedRedis;
                options.InstanceName = "bookinghub:";
            });
        }

        services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),
                LocalCacheExpiration = TimeSpan.FromMinutes(1)
            };
        });

        return services;
    }

    public static IServiceCollection AddModuleDbContext<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string schemaName)
        where TDbContext : DbContext
    {
        string connectionString = ConnectionStringResolver.RequirePostgres(configuration);

        services.AddDbContext<TDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(TDbContext).Assembly.FullName);
                    npgsqlOptions.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schemaName);
                });

            options.AddInterceptors(
                serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<TenantRlsConnectionInterceptor>());
        });

        services.AddScoped<IModuleMigrationRunner, ModuleMigrationRunner<TDbContext>>();
        return services;
    }
}
