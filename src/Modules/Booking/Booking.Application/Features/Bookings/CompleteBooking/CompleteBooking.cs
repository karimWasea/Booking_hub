using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Domain.Identifiers;
using Mediator;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Application.Features.Bookings.CompleteBooking;

public sealed record CompleteBookingCommand(Guid BookingId) : IBookingCommand<Result<Guid>>;

public sealed class CompleteBookingCommandHandler(
    IBookingRepository bookings,
    IBookingUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CompleteBookingCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        CompleteBookingCommand command,
        CancellationToken cancellationToken)
    {
        BookingEntity? booking = await bookings.GetByIdAsync(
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
