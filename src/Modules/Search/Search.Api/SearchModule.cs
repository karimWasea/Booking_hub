using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.Modules.Search.Application;
using BookingHub.Modules.Search.Infrastructure;
using BookingHub.Modules.Search.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Search.Api;

public static class SearchModule
{
    public static IServiceCollection AddSearchModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSearchApplication();
        services.AddSearchInfrastructure(configuration);
        services.AddEndpoints(typeof(SearchModule).Assembly);
        services.AddHealthChecks()
            .AddDbContextCheck<SearchDbContext>("postgres-search", tags: ["ready"]);

        return services;
    }
}
