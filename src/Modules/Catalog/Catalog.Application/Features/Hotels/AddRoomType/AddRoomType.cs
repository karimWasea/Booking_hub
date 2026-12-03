using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.AddRoomType;

public sealed record AddRoomTypeCommand(
    Guid HotelId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int Count) : ICatalogCommand<Result<Guid>>;

public sealed class AddRoomTypeCommandValidator : AbstractValidator<AddRoomTypeCommand>
{
    public AddRoomTypeCommandValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(RoomType.MaxNameLength);

        RuleFor(x => x.Capacity)
            .InclusiveBetween(RoomType.MinCapacity, RoomType.MaxCapacity);

        RuleFor(x => x.PricePerNight)
            .InclusiveBetween(0.01m, 1_000_000m);

        RuleFor(x => x.Count)
            .InclusiveBetween(RoomType.MinCount, RoomType.MaxCount);
    }
}

public sealed class AddRoomTypeCommandHandler(
    IHotelRepository hotels,
    ICatalogUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<AddRoomTypeCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        AddRoomTypeCommand command,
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

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);
            return Result<Guid>.Success(roomTypeResult.Value!.Id.Value);
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.UniqueViolation)
        {
            return Result<Guid>.Failure(Error.Conflict(
                "Hotel.DuplicateRoomType",
                "Duplicate room type",
                $"A room type named '{command.Name.Trim()}' already exists for this hotel."));
        }
    }
}
