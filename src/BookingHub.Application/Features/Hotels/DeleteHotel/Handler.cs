using BookingHub.Application.Abstractions.Caching;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common.Caching;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.DeleteHotel;

public sealed class DeleteHotelCommandHandler(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator) : ICommandHandler<DeleteHotelCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteHotelCommand command,
        CancellationToken cancellationToken)
    {
        HotelId hotelId = HotelId.From(command.HotelId);

        Hotel? hotel = await hotels.GetByIdForUpdateAsync(hotelId, cancellationToken);
        if (hotel is null)
        {
            return Result.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{command.HotelId}' was not found."));
        }

        if (await hotels.HasBookingsAsync(hotelId, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "Hotel.HasBookings",
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }

        hotels.Remove(hotel);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);
            return Result.Success();
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.ForeignKeyViolation)
        {
            return Result.Failure(Error.Conflict(
                "Hotel.HasBookings",
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }
    }
}
