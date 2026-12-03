using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.ChangeRoomTypePrice;

public sealed record ChangeRoomTypePriceCommand(
    Guid HotelId,
    Guid RoomTypeId,
    decimal PricePerNight) : ICatalogCommand<Result<Guid>>;

public sealed class ChangeRoomTypePriceCommandValidator : AbstractValidator<ChangeRoomTypePriceCommand>
{
    public ChangeRoomTypePriceCommandValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
        RuleFor(x => x.RoomTypeId).NotEmpty();

        RuleFor(x => x.PricePerNight)
            .InclusiveBetween(0.01m, 1_000_000m);
    }
}

public sealed class ChangeRoomTypePriceCommandHandler(
    IHotelRepository hotels,
    ICatalogUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<ChangeRoomTypePriceCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        ChangeRoomTypePriceCommand command,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdWithRoomTypesForUpdateAsync(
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
