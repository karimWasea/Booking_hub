using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Contracts;
using BookingHub.Modules.Search.Contracts.Dtos;

namespace BookingHub.Modules.Search.Application.Services;

public sealed class SearchApi(IHotelStatsStore hotelStats) : ISearchApi
{
    public Task<HotelStatsDto?> GetHotelStatsAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default) =>
        hotelStats.GetByHotelIdAsync(hotelId, cancellationToken);
}
