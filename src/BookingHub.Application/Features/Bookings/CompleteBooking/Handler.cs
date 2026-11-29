using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.CompleteBooking;

public sealed class CompleteBookingCommandHandler(
    IBookingRepository bookings,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CompleteBookingCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        CompleteBookingCommand command,
        CancellationToken cancellationToken)
    {
        Booking? booking = await bookings.GetByIdAsync(
            BookingId.From(command.BookingId),
            cancellationToken);

        if (booking is null)
        {
            return Result<Guid>.Failure(Error.NotFound(
                "Booking.NotFound",
                "Booking not found",
                $"Booking '{command.BookingId}' was not found."));
        }

        Result completeResult = booking.Complete(timeProvider.GetUtcNow());
        if (completeResult.IsFailure)
        {
            return Result<Guid>.Failure(completeResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<Guid>.Success(booking.Id.Value);
    }
}
