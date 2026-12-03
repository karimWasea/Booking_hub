using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Infrastructure.Data;
using BookingHub.Modules.Catalog.Infrastructure.Data.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Catalog.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<CatalogDbContext>(configuration, CatalogDbContext.SchemaName);

        services.AddScoped<IHotelRepository, HotelRepository>();
        services.AddScoped<IHotelReadRepository, HotelReadRepository>();
        services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();
        services.AddKeyedScoped<IUnitOfWork>(
            CatalogModuleConstants.ModuleName,
            static (sp, _) => sp.GetRequiredService<ICatalogUnitOfWork>());

        services.AddScoped<IModuleDataSeeder, CatalogDataSeeder>();

        return services;
    }
}
