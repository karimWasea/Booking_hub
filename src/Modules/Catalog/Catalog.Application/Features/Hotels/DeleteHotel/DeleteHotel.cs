using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Contracts;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.DeleteHotel;

public sealed record DeleteHotelCommand(Guid HotelId) : ICatalogCommand<Result>;

public sealed class DeleteHotelCommandHandler(
    IHotelRepository hotels,
    IBookingApi bookingApi,
    ICatalogUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<DeleteHotelCommand, Result>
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

        if (await bookingApi.HasBookingsForHotelAsync(command.HotelId, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "Hotel.HasBookings",
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }

        hotel.MarkDeleted(timeProvider.GetUtcNow());
        hotels.Remove(hotel);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);

        return Result.Success();
    }
}
