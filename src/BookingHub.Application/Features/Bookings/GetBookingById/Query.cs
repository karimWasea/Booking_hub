using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.GetBookingById;

public sealed record GetBookingByIdQuery(Guid BookingId) : IQuery<Result<BookingResponse>>;
