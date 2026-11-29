using BookingHub.Application.Abstractions.Caching;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common.Caching;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;

namespace BookingHub.Application.Features.Hotels.ChangeRoomTypePrice;

public sealed class ChangeRoomTypePriceCommandHandler(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<ChangeRoomTypePriceCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        ChangeRoomTypePriceCommand command,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdWithRoomTypesAsync(
            HotelId.From(command.HotelId),
            cancellationToken);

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

        Result<RoomType> changeResult = hotel.ChangeRoomTypePrice(
            RoomTypeId.From(command.RoomTypeId),
            priceResult.Value!,
            timeProvider.GetUtcNow());

        if (changeResult.IsFailure)
        {
            return Result<Guid>.Failure(changeResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);

        return Result<Guid>.Success(changeResult.Value!.Id.Value);
    }
}
