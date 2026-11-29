using BookingHub.Application.Dtos;

namespace BookingHub.Application.Abstractions.Read;

/// <summary>
/// Read side for hotel queries. Implementations must use no-tracking projections
/// shaped for the API, never tracked aggregates.
/// </summary>
public interface IHotelReadRepository
{
    Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<HotelResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoomTypeResponse>?> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default);
}
