using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.Modules.Catalog.Application;
using BookingHub.Modules.Catalog.Infrastructure;
using BookingHub.Modules.Catalog.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Catalog.Api;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCatalogApplication();
        services.AddCatalogInfrastructure(configuration);
        services.AddEndpoints(typeof(CatalogModule).Assembly);
        services.AddHealthChecks()
            .AddDbContextCheck<CatalogDbContext>("postgres-catalog", tags: ["ready"]);

        return services;
    }
}
