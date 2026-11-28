using BookingHub.Application.Abstractions.Events;
using BookingHub.Domain.Events;
using Microsoft.Extensions.Logging;

namespace BookingHub.Application.Events;

public sealed class BookingCreatedDomainEventHandler(
    ILogger<BookingCreatedDomainEventHandler> logger) : IDomainEventHandler<BookingCreatedDomainEvent>
{
    public Task HandleAsync(BookingCreatedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} created for room type {RoomTypeId} ({CheckIn}..{CheckOut}) total {TotalAmount} {Currency}",
            domainEvent.BookingId.Value,
            domainEvent.RoomTypeId.Value,
            domainEvent.Stay.CheckIn,
            domainEvent.Stay.CheckOut,
            domainEvent.TotalPrice.Amount,
            domainEvent.TotalPrice.Currency);

        return Task.CompletedTask;
    }
}

public sealed class BookingConfirmedDomainEventHandler(
    ILogger<BookingConfirmedDomainEventHandler> logger) : IDomainEventHandler<BookingConfirmedDomainEvent>
{
    public Task HandleAsync(BookingConfirmedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} confirmed for room type {RoomTypeId}",
            domainEvent.BookingId.Value,
            domainEvent.RoomTypeId.Value);

        return Task.CompletedTask;
    }
}

public sealed class BookingCancelledDomainEventHandler(
    ILogger<BookingCancelledDomainEventHandler> logger) : IDomainEventHandler<BookingCancelledDomainEvent>
{
    public Task HandleAsync(BookingCancelledDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} cancelled for room type {RoomTypeId} with fee {FeeAmount} {Currency}",
            domainEvent.BookingId.Value,
            domainEvent.RoomTypeId.Value,
            domainEvent.CancellationFee.Amount,
            domainEvent.CancellationFee.Currency);

        return Task.CompletedTask;
    }
}

public sealed class BookingCompletedDomainEventHandler(
    ILogger<BookingCompletedDomainEventHandler> logger) : IDomainEventHandler<BookingCompletedDomainEvent>
{
    public Task HandleAsync(BookingCompletedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} completed",
            domainEvent.BookingId.Value);

        return Task.CompletedTask;
    }
}

public sealed class HotelCreatedDomainEventHandler(
    ILogger<HotelCreatedDomainEventHandler> logger) : IDomainEventHandler<HotelCreatedDomainEvent>
{
    public Task HandleAsync(HotelCreatedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Hotel {HotelId} created: {HotelName} in {City}",
            domainEvent.HotelId.Value,
            domainEvent.Name,
            domainEvent.City);

        return Task.CompletedTask;
    }
}
