using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.Modules.Notifications.Application.Abstractions;
using BookingHub.Modules.Notifications.Infrastructure.Data;
using BookingHub.Modules.Notifications.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Notifications.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<NotificationsDbContext>(configuration, NotificationsDbContext.SchemaName);

        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddScoped<INotificationDeliveryRepository, NotificationDeliveryRepository>();
        services.AddScoped<INotificationsUnitOfWork, NotificationsUnitOfWork>();
        services.AddKeyedScoped<IUnitOfWork>(
            NotificationsModuleConstants.ModuleName,
            static (sp, _) => sp.GetRequiredService<INotificationsUnitOfWork>());

        return services;
    }
}
