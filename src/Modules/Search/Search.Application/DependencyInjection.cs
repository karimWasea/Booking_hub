using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Catalog.Contracts.Events;
using BookingHub.Modules.Search.Application.Consumers;
using BookingHub.Modules.Search.Application.Services;
using BookingHub.Modules.Search.Contracts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Search.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddSearchApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<ISearchApi, SearchApi>();

        services.AddScoped<IIntegrationEventHandler<HotelCreatedIntegrationEvent>, SearchCatalogEventsConsumer>();
        services.AddScoped<IIntegrationEventHandler<HotelUpdatedIntegrationEvent>, SearchCatalogEventsConsumer>();
        services.AddScoped<IIntegrationEventHandler<HotelDeletedIntegrationEvent>, SearchCatalogEventsConsumer>();
        services.AddScoped<IIntegrationEventHandler<RoomTypeAddedIntegrationEvent>, SearchCatalogEventsConsumer>();
        services.AddScoped<IIntegrationEventHandler<RoomTypePriceChangedIntegrationEvent>, SearchCatalogEventsConsumer>();

        services.AddScoped<IIntegrationEventHandler<BookingCreatedIntegrationEvent>, SearchBookingEventsConsumer>();
        services.AddScoped<IIntegrationEventHandler<BookingCancelledIntegrationEvent>, SearchBookingEventsConsumer>();

        return services;
    }
}
