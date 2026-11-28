using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;

namespace BookingHub.Application.Abstractions.Persistence;

public interface IHotelRepository
{
    Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken);

    Task<Hotel?> GetByIdAsync(HotelId id, CancellationToken cancellationToken);

    Task<Hotel?> GetByIdWithRoomTypesAsync(HotelId id, CancellationToken cancellationToken);

    Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken);

    Task<Hotel?> GetByIdNoTrackingAsync(HotelId id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(HotelId id, CancellationToken cancellationToken);

    Task AddAsync(Hotel hotel, CancellationToken cancellationToken);

    void Remove(Hotel hotel);

    Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(HotelId hotelId, CancellationToken cancellationToken);

    Task<bool> RoomTypeNameExistsAsync(HotelId hotelId, string name, CancellationToken cancellationToken);

    Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken);

    Task<bool> HasBookingsAsync(HotelId hotelId, CancellationToken cancellationToken);

    Task<HotelSearchData> SearchAsync(HotelSearchCriteria criteria, CancellationToken cancellationToken);
}
