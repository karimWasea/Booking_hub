using BookingHub.Domain.Entities;

namespace BookingHub.Application.Abstractions.Persistence;

public interface IHotelRepository
{
    Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken);

    Task<Hotel?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Hotel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<Hotel?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(Hotel hotel, CancellationToken cancellationToken);

    void Remove(Hotel hotel);

    Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(Guid hotelId, CancellationToken cancellationToken);

    Task<bool> RoomTypeNameExistsAsync(Guid hotelId, string name, CancellationToken cancellationToken);

    Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken);

    Task<bool> HasBookingsAsync(Guid hotelId, CancellationToken cancellationToken);

    Task<HotelSearchData> SearchAsync(HotelSearchCriteria criteria, CancellationToken cancellationToken);
}
