using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.CancelBooking;

public sealed record CancelBookingCommand(Guid BookingId) : ICommand<Result<Guid>>;
