using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetRoomTypes;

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
