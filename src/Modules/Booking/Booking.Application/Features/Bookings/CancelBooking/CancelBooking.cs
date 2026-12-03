using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.Policies;
using Mediator;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Application.Features.Bookings.CancelBooking;

public sealed record CancelBookingCommand(Guid BookingId) : IBookingCommand<Result<Guid>>;

public sealed class CancelBookingCommandHandler(
    IBookingRepository bookings,
    IRoomInventoryRepository inventories,
    IBookingUnitOfWork unitOfWork,
    ICancellationPolicy cancellationPolicy,
    TimeProvider timeProvider) : ICommandHandler<CancelBookingCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        CancelBookingCommand command,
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
