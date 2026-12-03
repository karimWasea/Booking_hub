using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.Modules.Notifications.Application;
using BookingHub.Modules.Notifications.Infrastructure;
using BookingHub.Modules.Notifications.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Notifications.Api;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddNotificationsApplication();
        services.AddNotificationsInfrastructure(configuration);
        services.AddEndpoints(typeof(NotificationsModule).Assembly);
        services.AddHealthChecks()
            .AddDbContextCheck<NotificationsDbContext>("postgres-notifications", tags: ["ready"]);

        return services;
    }
}
