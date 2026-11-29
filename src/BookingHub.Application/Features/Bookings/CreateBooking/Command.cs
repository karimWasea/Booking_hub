using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.CreateBooking;

public sealed record CreateBookingCommand(
    Guid RoomTypeId,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests) : ICommand<Result<Guid>>;
