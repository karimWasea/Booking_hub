using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.GetBookingById;

public sealed class GetBookingByIdQueryHandler(IBookingReadRepository bookings)
    : IQueryHandler<GetBookingByIdQuery, Result<BookingResponse>>
{
    public async ValueTask<Result<BookingResponse>> Handle(
        GetBookingByIdQuery query,
        CancellationToken cancellationToken)
    {
        BookingResponse? booking = await bookings.GetByIdAsync(query.BookingId, cancellationToken);

        return booking is null
            ? Result<BookingResponse>.Failure(Error.NotFound(
                "Booking.NotFound",
                "Booking not found",
                $"Booking '{query.BookingId}' was not found."))
            : Result<BookingResponse>.Success(booking);
    }
}
