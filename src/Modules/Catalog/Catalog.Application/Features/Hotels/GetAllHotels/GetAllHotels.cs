using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.GetAllHotels;

public sealed record GetAllHotelsQuery : IQuery<IReadOnlyList<HotelResponse>>;

public sealed class GetAllHotelsQueryHandler(IHotelReadRepository hotels)
    : IQueryHandler<GetAllHotelsQuery, IReadOnlyList<HotelResponse>>
{
    public async ValueTask<IReadOnlyList<HotelResponse>> Handle(
        GetAllHotelsQuery query,
        CancellationToken cancellationToken) =>
        await hotels.GetAllAsync(cancellationToken);
}
