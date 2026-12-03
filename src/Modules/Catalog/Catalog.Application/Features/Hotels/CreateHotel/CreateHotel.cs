using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.CreateHotel;

public sealed record CreateHotelCommand(
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : ICatalogCommand<Result<Guid>>;

public sealed class CreateHotelCommandValidator : AbstractValidator<CreateHotelCommand>
{
    public CreateHotelCommandValidator()
    {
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

public sealed class CreateHotelCommandHandler(
    IHotelRepository hotels,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateHotelCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        CreateHotelCommand command,
        CancellationToken cancellationToken)
    {
        Result<Address> addressResult = Address.Create(command.City, command.Address);
        if (addressResult.IsFailure)
        {
            return Result<Guid>.Failure(addressResult.Error!);
        }

        Result<Hotel> hotelResult = Hotel.Create(
            command.Name,
            addressResult.Value!,
            command.Stars,
            command.Description,
            nowUtc: timeProvider.GetUtcNow());

        if (hotelResult.IsFailure)
        {
            return Result<Guid>.Failure(hotelResult.Error!);
        }

        Hotel hotel = hotelResult.Value!;
        await hotels.AddAsync(hotel, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(hotel.Id.Value);
    }
}
