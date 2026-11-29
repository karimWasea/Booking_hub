using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.CompleteBooking;

public sealed record CompleteBookingCommand(Guid BookingId) : ICommand<Result<Guid>>;
