using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.UpdateHotel;

public sealed record UpdateHotelCommand(
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : ICatalogCommand<Result<Guid>>;

public sealed class UpdateHotelCommandValidator : AbstractValidator<UpdateHotelCommand>
{
    public UpdateHotelCommandValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(Hotel.MaxNameLength);

        RuleFor(x => x.City)
            .NotEmpty()
            .MaximumLength(Address.MaxCityLength);

        RuleFor(x => x.Address)
            .NotEmpty()
            .MaximumLength(Address.MaxStreetLength);

        RuleFor(x => x.Stars)
            .InclusiveBetween(Hotel.MinStars, Hotel.MaxStars);

        RuleFor(x => x.Description)
            .MaximumLength(Hotel.MaxDescriptionLength)
            .When(x => x.Description is not null);
    }
}

public sealed class UpdateHotelCommandHandler(
    IHotelRepository hotels,
    ICatalogUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<UpdateHotelCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        UpdateHotelCommand command,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdForUpdateAsync(
            HotelId.From(command.HotelId),
            cancellationToken);

        if (hotel is null)
        {
            return Result<Guid>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{command.HotelId}' was not found."));
        }

        Result<Address> addressResult = Address.Create(command.City, command.Address);
        if (addressResult.IsFailure)
        {
            return Result<Guid>.Failure(addressResult.Error!);
        }

        Result updateResult = hotel.UpdateDetails(
            command.Name,
            addressResult.Value!,
            command.Stars,
            command.Description,
            timeProvider.GetUtcNow());

        if (updateResult.IsFailure)
        {
            return Result<Guid>.Failure(updateResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);

        return Result<Guid>.Success(hotel.Id.Value);
    }
}
