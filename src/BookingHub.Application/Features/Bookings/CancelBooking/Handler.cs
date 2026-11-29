using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Bookings.CancelBooking;

public sealed class CancelBookingCommandHandler(
    IBookingRepository bookings,
    IRoomInventoryRepository inventories,
    IUnitOfWork unitOfWork,
    ICancellationPolicy cancellationPolicy,
    TimeProvider timeProvider) : ICommandHandler<CancelBookingCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        CancelBookingCommand command,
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

        Result cancelResult = booking.Cancel(timeProvider.GetUtcNow(), cancellationPolicy);
        if (cancelResult.IsFailure)
        {
            return Result<Guid>.Failure(cancelResult.Error!);
        }

        IReadOnlyList<RoomInventory> stayInventories = await inventories.GetForStayAsync(
            booking.RoomTypeId,
            booking.Stay,
            cancellationToken);

        foreach (RoomInventory inventory in stayInventories)
        {
            if (inventory.ReservedCount > 0)
            {
                Result releaseResult = inventory.Release(1);
                if (releaseResult.IsFailure)
                {
                    return Result<Guid>.Failure(releaseResult.Error!);
                }
            }
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<Guid>.Success(booking.Id.Value);
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.ConcurrencyConflict)
        {
            return Result<Guid>.Failure(Error.Conflict(
                "Booking.ConcurrencyConflict",
                "Concurrency conflict",
                $"Booking '{command.BookingId}' could not be cancelled due to a concurrent modification. Please retry."));
        }
    }
}
