using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Tenants.Application.Abstractions;
using BookingHub.Modules.Tenants.Infrastructure.Data;
using BookingHub.Modules.Tenants.Infrastructure.Data.Repositories;
using BookingHub.Modules.Tenants.Infrastructure.Keycloak;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Tenants.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTenantsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<TenantsDbContext>(configuration, TenantsDbContext.SchemaName);

        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantMembershipRepository, TenantMembershipRepository>();
        services.AddScoped<ITenantsUnitOfWork, TenantsUnitOfWork>();
        services.AddKeyedScoped<IUnitOfWork>(
            TenantsModuleConstants.ModuleName,
            static (sp, _) => sp.GetRequiredService<ITenantsUnitOfWork>());

        services.AddScoped<IModuleDataSeeder, TenantsDataSeeder>();
        services.AddHttpClient<IKeycloakAdminClient, KeycloakAdminClient>();

        return services;
    }
}
