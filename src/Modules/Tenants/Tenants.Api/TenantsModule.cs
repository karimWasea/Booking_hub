using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.Modules.Tenants.Application;
using BookingHub.Modules.Tenants.Infrastructure;
using BookingHub.Modules.Tenants.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Tenants.Api;

public static class TenantsModule
{
    public static IServiceCollection AddTenantsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddTenantsApplication();
        services.AddTenantsInfrastructure(configuration);
        services.AddEndpoints(typeof(TenantsModule).Assembly);

        services.AddHealthChecks()
            .AddDbContextCheck<TenantsDbContext>(name: "tenants-postgres", tags: ["ready"]);

        return services;
    }
}
