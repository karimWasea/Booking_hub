using BookingHub.Application.Abstractions.Caching;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common.Caching;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;

namespace BookingHub.Application.Features.Hotels.UpdateHotel;

public sealed class UpdateHotelCommandHandler(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator) : ICommandHandler<UpdateHotelCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        UpdateHotelCommand command,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdAsync(HotelId.From(command.HotelId), cancellationToken);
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
            command.Description);

        if (updateResult.IsFailure)
        {
            return Result<Guid>.Failure(updateResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidator.RemoveAsync(HotelCacheKeys.For(command.HotelId), cancellationToken);

        return Result<Guid>.Success(hotel.Id.Value);
    }
}
