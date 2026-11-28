using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;

namespace BookingHub.Application.Services;

public interface IHotelService
{
    Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken);

    Task<Result<HotelResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<HotelResponse>> CreateAsync(CreateHotelRequest request, CancellationToken cancellationToken);

    Task<Result<HotelResponse>> UpdateAsync(
        Guid id,
        UpdateHotelRequest request,
        CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<RoomTypeResponse>>> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken);

    Task<Result<RoomTypeResponse>> CreateRoomTypeAsync(
        Guid hotelId,
        CreateRoomTypeRequest request,
        CancellationToken cancellationToken);

    Task<Result<RoomTypeResponse>> ChangeRoomTypePriceAsync(
        Guid hotelId,
        Guid roomTypeId,
        ChangeRoomTypePriceRequest request,
        CancellationToken cancellationToken);
}
