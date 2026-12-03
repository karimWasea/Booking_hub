using BookingHub.Modules.Search.Contracts.Dtos;

namespace BookingHub.Modules.Search.Contracts;

public interface ISearchApi
{
    Task<HotelStatsDto?> GetHotelStatsAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default);
}
