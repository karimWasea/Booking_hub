using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Catalog.Contracts.Events;
using BookingHub.Modules.Search.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Search.Application.Consumers;

public sealed class SearchCatalogEventsConsumer(
    ISearchProjectionStore projectionStore,
    IHotelStatsStore hotelStatsStore,
    ILogger<SearchCatalogEventsConsumer> logger)
    : IIntegrationEventHandler<HotelCreatedIntegrationEvent>,
      IIntegrationEventHandler<HotelUpdatedIntegrationEvent>,
      IIntegrationEventHandler<HotelDeletedIntegrationEvent>,
      IIntegrationEventHandler<RoomTypeAddedIntegrationEvent>,
      IIntegrationEventHandler<RoomTypePriceChangedIntegrationEvent>
{
    public async Task HandleAsync(
        HotelCreatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await projectionStore.UpsertHotelAsync(
            integrationEvent.HotelId,
            integrationEvent.Name,
            integrationEvent.City,
            integrationEvent.Address,
            integrationEvent.Stars,
            integrationEvent.Description,
            cancellationToken);

        logger.LogDebug("Search read model indexed new hotel {HotelId}", integrationEvent.HotelId);
    }

    public async Task HandleAsync(
        HotelUpdatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await projectionStore.UpsertHotelAsync(
            integrationEvent.HotelId,
            integrationEvent.Name,
            integrationEvent.City,
            integrationEvent.Address,
            integrationEvent.Stars,
            integrationEvent.Description,
            cancellationToken);

        await hotelStatsStore.UpdateHotelMetadataAsync(
            integrationEvent.HotelId,
            integrationEvent.Name,
            integrationEvent.City,
            integrationEvent.OccurredAtUtc,
            cancellationToken);
    }

    public Task HandleAsync(
        HotelDeletedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default) =>
        projectionStore.DeleteHotelAsync(integrationEvent.HotelId, cancellationToken);

    public Task HandleAsync(
        RoomTypeAddedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default) =>
        projectionStore.UpsertRoomTypeAsync(
            integrationEvent.RoomTypeId,
            integrationEvent.HotelId,
            integrationEvent.Name,
            integrationEvent.Capacity,
            integrationEvent.PricePerNight,
            integrationEvent.Currency,
            integrationEvent.Count,
            cancellationToken);

    public Task HandleAsync(
        RoomTypePriceChangedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default) =>
        projectionStore.UpdateRoomTypePriceAsync(
            integrationEvent.RoomTypeId,
            integrationEvent.NewPrice,
            integrationEvent.Currency,
            cancellationToken);
}

public sealed class SearchBookingEventsConsumer(
    ISearchProjectionStore projectionStore,
    IHotelStatsStore hotelStatsStore,
    ILogger<SearchBookingEventsConsumer> logger)
    : IIntegrationEventHandler<BookingCreatedIntegrationEvent>,
      IIntegrationEventHandler<BookingCancelledIntegrationEvent>
{
    public async Task HandleAsync(
        BookingCreatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await projectionStore.AdjustReservedCountAsync(
            integrationEvent.RoomTypeId,
            integrationEvent.CheckIn,
            integrationEvent.CheckOut,
            delta: 1,
            cancellationToken);

        await hotelStatsStore.IncrementAsync(
            integrationEvent.HotelId,
            integrationEvent.HotelName,
            integrationEvent.HotelCity,
            integrationEvent.TotalPrice,
            integrationEvent.Currency,
            integrationEvent.OccurredAtUtc,
            cancellationToken);

        logger.LogDebug(
            "Search projections updated for booking {BookingId} (hotel {HotelId})",
            integrationEvent.BookingId,
            integrationEvent.HotelId);
    }

    public async Task HandleAsync(
        BookingCancelledIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await projectionStore.AdjustReservedCountAsync(
            integrationEvent.RoomTypeId,
            integrationEvent.CheckIn,
            integrationEvent.CheckOut,
            delta: -1,
            cancellationToken);

        logger.LogDebug(
            "Search availability released for cancelled booking {BookingId}",
            integrationEvent.BookingId);
    }
}
