using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;

namespace BookingHub.Application.Features.Hotels.CreateHotel;

public sealed class CreateHotelCommandHandler(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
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
