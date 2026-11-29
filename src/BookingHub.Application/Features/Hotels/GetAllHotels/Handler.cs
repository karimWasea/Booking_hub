using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetAllHotels;

public sealed class GetAllHotelsQueryHandler(IHotelReadRepository hotels)
    : IQueryHandler<GetAllHotelsQuery, Result<IReadOnlyList<HotelResponse>>>
{
    public async ValueTask<Result<IReadOnlyList<HotelResponse>>> Handle(
        GetAllHotelsQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<HotelResponse> hotelsResult = await hotels.GetAllAsync(cancellationToken);
        return Result<IReadOnlyList<HotelResponse>>.Success(hotelsResult);
    }
}
