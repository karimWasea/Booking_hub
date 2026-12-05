using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.Modules.Tenants.Application.Events;
using BookingHub.Modules.Tenants.Application.Services;
using BookingHub.Modules.Tenants.Contracts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Tenants.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTenantsApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<ITenantSettingsApi, TenantSettingsApi>();
        services.AddSingleton<IDomainEventMapper, TenantsDomainEventMapper>();
        return services;
    }
}
