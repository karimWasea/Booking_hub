using BookingHub.Application.Abstractions.Caching;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common.Caching;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;

namespace BookingHub.Application.Features.Hotels.AddRoomType;

public sealed class AddRoomTypeCommandHandler(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<AddRoomTypeCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        AddRoomTypeCommand command,
        CancellationToken cancellationToken)
    {
        HotelId hotelId = HotelId.From(command.HotelId);

        // Lock the parent hotel row so the aggregate's duplicate-name invariant serializes.
        Hotel? hotel = await hotels.GetByIdForUpdateAsync(hotelId, cancellationToken);
        if (hotel is null)
        {
            return Result<Guid>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{command.HotelId}' was not found."));
        }

        Result<Money> priceResult = Money.Create(command.PricePerNight);
        if (priceResult.IsFailure)
        {
            return Result<Guid>.Failure(priceResult.Error!);
        }

        Result<RoomType> roomTypeResult = hotel.AddRoomType(
            command.Name,
            command.Capacity,
            priceResult.Value!,
            command.Count,
            nowUtc: timeProvider.GetUtcNow());

        if (roomTypeResult.IsFailure)
        {
            return Result<Guid>.Failure(roomTypeResult.Error!);
        }

        RoomType roomType = roomTypeResult.Value!;
        await hotels.AddRoomTypeAsync(roomType, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);
            return Result<Guid>.Success(roomType.Id.Value);
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.UniqueViolation)
        {
            return Result<Guid>.Failure(Error.Conflict(
                "Hotel.DuplicateRoomType",
                "Duplicate room type",
                $"A room type named '{roomType.Name}' already exists for this hotel."));
        }
    }
}
