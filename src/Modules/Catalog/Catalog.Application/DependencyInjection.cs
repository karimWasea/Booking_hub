using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.Modules.Catalog.Application.Events;
using BookingHub.Modules.Catalog.Application.Services;
using BookingHub.Modules.Catalog.Contracts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<ICatalogApi, CatalogApi>();
        services.AddSingleton<IDomainEventMapper, CatalogDomainEventMapper>();
        return services;
    }
}
