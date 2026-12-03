using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.GetRoomTypes;

public sealed record GetRoomTypesQuery(Guid HotelId)
    : IQuery<Result<IReadOnlyList<RoomTypeResponse>>>;

public sealed class GetRoomTypesQueryValidator : AbstractValidator<GetRoomTypesQuery>
{
    public GetRoomTypesQueryValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
    }
}

public sealed class GetRoomTypesQueryHandler(IHotelReadRepository hotels)
    : IQueryHandler<GetRoomTypesQuery, Result<IReadOnlyList<RoomTypeResponse>>>
{
    public async ValueTask<Result<IReadOnlyList<RoomTypeResponse>>> Handle(
        GetRoomTypesQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RoomTypeResponse>? roomTypes =
            await hotels.GetRoomTypesAsync(query.HotelId, cancellationToken);

        return roomTypes is null
            ? Result<IReadOnlyList<RoomTypeResponse>>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{query.HotelId}' was not found."))
            : Result<IReadOnlyList<RoomTypeResponse>>.Success(roomTypes);
    }
}
