using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Infrastructure.Data;
using BookingHub.Modules.Search.Infrastructure.Data.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Search.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSearchInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<SearchDbContext>(configuration, SearchDbContext.SchemaName);

        services.AddScoped<ISearchReadRepository, HotelSearchReadRepository>();
        services.AddScoped<ISearchProjectionStore, SearchProjectionStore>();
        services.AddScoped<IHotelStatsStore, HotelStatsStore>();
        services.AddScoped<IModuleDataSeeder, SearchDataSeeder>();

        return services;
    }
}
