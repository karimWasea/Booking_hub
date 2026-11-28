using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Services;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Application.Services;

public sealed class HotelService(IHotelRepository hotels, IUnitOfWork unitOfWork) : IHotelService
{
    public async Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Hotel> entities = await hotels.GetAllAsync(cancellationToken);
        return entities.Select(hotel => hotel.ToResponse()).ToList();
    }

    public async Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken)
    {
        int guests = request.Guests ?? 1;
        int page = request.Page ?? 1;
        int pageSize = request.PageSize ?? 10;

        var criteria = new HotelSearchCriteria(
            request.City,
            request.CheckIn,
            request.CheckOut,
            guests,
            page,
            pageSize);

        HotelSearchData data = await hotels.SearchAsync(criteria, cancellationToken);

        int? nights = request.CheckIn.HasValue && request.CheckOut.HasValue
            ? BookingPolicy.CalculateNights(request.CheckIn.Value, request.CheckOut.Value)
            : null;

        List<HotelSearchItemResponse> items = data.Hotels
            .Select(hotel =>
            {
                List<AvailableRoomTypeResponse> roomTypes = hotel.RoomTypes
                    .Where(roomType => roomType.Capacity >= guests && roomType.Count > 0)
                    .OrderBy(roomType => roomType.PricePerNight)
                    .ThenBy(roomType => roomType.Name)
                    .Select(roomType =>
                    {
                        int availableCount = roomType.Count;
                        if (request.CheckIn.HasValue && request.CheckOut.HasValue)
                        {
                            IReadOnlyList<DateRange> active =
                                data.OverlappingBookings.GetValueOrDefault(roomType.Id) ?? [];
                            int maxOccupied = RoomAvailability.GetMaxOccupiedRooms(
                                request.CheckIn.Value,
                                request.CheckOut.Value,
                                active);
                            availableCount = roomType.Count - maxOccupied;
                        }

                        return new AvailableRoomTypeResponse(
                            roomType.Id,
                            roomType.Name,
                            roomType.Capacity,
                            roomType.PricePerNight,
                            availableCount,
                            nights.HasValue ? nights.Value * roomType.PricePerNight : null);
                    })
                    .Where(roomType => roomType.AvailableCount > 0)
                    .ToList();

                return new HotelSearchItemResponse(
                    hotel.Id,
                    hotel.Name,
                    hotel.City,
                    hotel.Address,
                    hotel.Stars,
                    hotel.Description,
                    roomTypes);
            })
            .ToList();

        int totalPages = data.TotalCount == 0
            ? 0
            : (int)Math.Ceiling(data.TotalCount / (double)pageSize);

        return new PagedResponse<HotelSearchItemResponse>(
            items,
            page,
            pageSize,
            data.TotalCount,
            totalPages);
    }

    public async Task<HotelResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdNoTrackingAsync(id, cancellationToken);
        return hotel?.ToResponse();
    }

    public async Task<HotelResponse> CreateAsync(
        CreateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Hotel hotel = request.ToEntity();
        await hotels.AddAsync(hotel, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return hotel.ToResponse();
    }

    public async Task<HotelResponse?> UpdateAsync(
        Guid id,
        UpdateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdAsync(id, cancellationToken);
        if (hotel is null)
        {
            return null;
        }

        request.ApplyTo(hotel);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return hotel.ToResponse();
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdAsync(id, cancellationToken);
        if (hotel is null)
        {
            return Result.Failure(ServiceError.NotFound(
                "Hotel not found",
                $"Hotel '{id}' was not found."));
        }

        if (await hotels.HasBookingsAsync(id, cancellationToken))
        {
            return Result.Failure(ServiceError.Conflict(
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }

        hotels.Remove(hotel);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<IReadOnlyList<RoomTypeResponse>?> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken)
    {
        if (!await hotels.ExistsAsync(hotelId, cancellationToken))
        {
            return null;
        }

        IReadOnlyList<RoomType> roomTypes = await hotels.GetRoomTypesAsync(hotelId, cancellationToken);
        return roomTypes.Select(roomType => roomType.ToResponse()).ToList();
    }

    public async Task<Result<RoomTypeResponse>> CreateRoomTypeAsync(
        Guid hotelId,
        CreateRoomTypeRequest request,
        CancellationToken cancellationToken)
    {
        if (!await hotels.ExistsAsync(hotelId, cancellationToken))
        {
            return Result<RoomTypeResponse>.Failure(ServiceError.NotFound(
                "Hotel not found",
                $"Hotel '{hotelId}' was not found."));
        }

        string normalizedName = request.Name.Trim();
        if (await hotels.RoomTypeNameExistsAsync(hotelId, normalizedName, cancellationToken))
        {
            return Result<RoomTypeResponse>.Failure(ServiceError.Conflict(
                "Duplicate room type",
                $"A room type named '{normalizedName}' already exists for this hotel."));
        }

        RoomType roomType = request.ToEntity(hotelId);
        await hotels.AddRoomTypeAsync(roomType, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<RoomTypeResponse>.Success(roomType.ToResponse());
    }
}
