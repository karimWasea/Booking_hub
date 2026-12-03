using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Contracts.Dtos;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Booking.Application.Features.Bookings.GetBookingById;

public sealed record GetBookingByIdQuery(Guid BookingId) : IQuery<Result<BookingResponse>>;

public sealed class GetBookingByIdQueryValidator : AbstractValidator<GetBookingByIdQuery>
{
    public GetBookingByIdQueryValidator()
    {
        RuleFor(x => x.BookingId).NotEmpty();
    }
}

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
