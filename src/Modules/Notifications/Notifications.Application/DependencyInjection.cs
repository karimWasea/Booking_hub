using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Notifications.Application.Consumers;
using BookingHub.Modules.Notifications.Application.Services;
using BookingHub.Modules.Notifications.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Notifications.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsApplication(this IServiceCollection services)
    {
        services.AddScoped<INotificationsApi, NotificationsApi>();
        services.AddScoped<IIntegrationEventHandler<BookingCreatedIntegrationEvent>, BookingNotificationsConsumer>();
        services.AddScoped<IIntegrationEventHandler<BookingCancelledIntegrationEvent>, BookingNotificationsConsumer>();
        return services;
    }
}
