using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Application.Services;

public sealed class HotelService(
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    IPricingPolicy pricingPolicy,
    TimeProvider timeProvider) : IHotelService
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

        bool hasDateRange = request.CheckIn.HasValue && request.CheckOut.HasValue;
        DateRange? stay = null;
        if (hasDateRange)
        {
            Result<DateRange> stayResult = DateRange.Create(request.CheckIn!.Value, request.CheckOut!.Value);
            if (stayResult.IsFailure)
            {
                return new PagedResponse<HotelSearchItemResponse>([], page, pageSize, 0, 0);
            }

            stay = stayResult.Value!;
        }

        var criteria = new HotelSearchCriteria(
            request.City,
            request.CheckIn,
            request.CheckOut,
            guests,
            page,
            pageSize);

        HotelSearchData data = await hotels.SearchAsync(criteria, cancellationToken);

        List<HotelSearchItemResponse> items = data.Hotels
            .Select(hotel =>
            {
                List<AvailableRoomTypeResponse> roomTypes = hotel.RoomTypes
                    .Where(roomType => roomType.Capacity >= guests && roomType.Count > 0)
                    .OrderBy(roomType => roomType.PricePerNight.Amount)
                    .ThenBy(roomType => roomType.Name)
                    .Select(roomType =>
                    {
                        int availableCount = roomType.Count;
                        if (stay is not null)
                        {
                            IReadOnlyList<RoomInventory> roomInventories =
                                data.Inventories.GetValueOrDefault(roomType.Id) ?? [];
                            Dictionary<DateOnly, RoomInventory> invByDate =
                                roomInventories.ToDictionary(inv => inv.Date);
                            availableCount = stay.EnumerateNights()
                                .Min(date => invByDate.TryGetValue(date, out RoomInventory? inv)
                                    ? inv.AvailableCount
                                    : roomType.Count);
                        }

                        decimal? totalPrice = stay is not null
                            ? pricingPolicy.CalculateTotalPrice(roomType.PricePerNight, stay).Amount
                            : null;

                        return new AvailableRoomTypeResponse(
                            roomType.Id.Value,
                            roomType.Name,
                            roomType.Capacity,
                            roomType.PricePerNight.Amount,
                            availableCount,
                            totalPrice,
                            roomType.PricePerNight.Currency);
                    })
                    .Where(roomType => roomType.AvailableCount > 0)
                    .ToList();

                return new HotelSearchItemResponse(
                    hotel.Id.Value,
                    hotel.Name,
                    hotel.Address.City,
                    hotel.Address.Street,
                    hotel.Stars,
                    hotel.Description,
                    roomTypes);
            })
            .Where(hotel => hotel.RoomTypes.Count > 0)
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

    public async Task<Result<HotelResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdNoTrackingAsync(HotelId.From(id), cancellationToken);
        if (hotel is null)
        {
            return Result<HotelResponse>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{id}' was not found."));
        }

        return Result<HotelResponse>.Success(hotel.ToResponse());
    }

    public async Task<Result<HotelResponse>> CreateAsync(
        CreateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Result<Address> addressResult = Address.Create(request.City, request.Address);
        if (addressResult.IsFailure)
        {
            return Result<HotelResponse>.Failure(addressResult.Error!);
        }

        Result<Hotel> hotelResult = Hotel.Create(
            request.Name,
            addressResult.Value!,
            request.Stars,
            request.Description,
            nowUtc: timeProvider.GetUtcNow());

        if (hotelResult.IsFailure)
        {
            return Result<HotelResponse>.Failure(hotelResult.Error!);
        }

        Hotel hotel = hotelResult.Value!;
        await hotels.AddAsync(hotel, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<HotelResponse>.Success(hotel.ToResponse());
    }

    public async Task<Result<HotelResponse>> UpdateAsync(
        Guid id,
        UpdateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdAsync(HotelId.From(id), cancellationToken);
        if (hotel is null)
        {
            return Result<HotelResponse>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{id}' was not found."));
        }

        Result<Address> addressResult = Address.Create(request.City, request.Address);
        if (addressResult.IsFailure)
        {
            return Result<HotelResponse>.Failure(addressResult.Error!);
        }

        Result updateResult = hotel.UpdateDetails(
            request.Name,
            addressResult.Value!,
            request.Stars,
            request.Description);

        if (updateResult.IsFailure)
        {
            return Result<HotelResponse>.Failure(updateResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<HotelResponse>.Success(hotel.ToResponse());
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        HotelId hotelId = HotelId.From(id);
        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        Hotel? hotel = await hotels.GetByIdForUpdateAsync(hotelId, cancellationToken);
        if (hotel is null)
        {
            return Result.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{id}' was not found."));
        }

        if (await hotels.HasBookingsAsync(hotelId, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "Hotel.HasBookings",
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }

        hotels.Remove(hotel);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.ForeignKeyViolation)
        {
            return Result.Failure(Error.Conflict(
                "Hotel.HasBookings",
                "Hotel has bookings",
                "Cannot delete a hotel that has existing bookings."));
        }
    }

    public async Task<Result<IReadOnlyList<RoomTypeResponse>>> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken)
    {
        HotelId typedHotelId = HotelId.From(hotelId);
        if (!await hotels.ExistsAsync(typedHotelId, cancellationToken))
        {
            return Result<IReadOnlyList<RoomTypeResponse>>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{hotelId}' was not found."));
        }

        IReadOnlyList<RoomType> roomTypes = await hotels.GetRoomTypesAsync(typedHotelId, cancellationToken);
        return Result<IReadOnlyList<RoomTypeResponse>>.Success(
            roomTypes.Select(roomType => roomType.ToResponse()).ToList());
    }

    public async Task<Result<RoomTypeResponse>> CreateRoomTypeAsync(
        Guid hotelId,
        CreateRoomTypeRequest request,
        CancellationToken cancellationToken)
    {
        HotelId typedHotelId = HotelId.From(hotelId);
        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        // Lock the parent hotel row and load existing room types so aggregate invariants serialize safely.
        Hotel? hotel = await hotels.GetByIdForUpdateAsync(typedHotelId, cancellationToken);
        if (hotel is null)
        {
            return Result<RoomTypeResponse>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{hotelId}' was not found."));
        }

        Result<Money> priceResult = Money.Create(request.PricePerNight);
        if (priceResult.IsFailure)
        {
            return Result<RoomTypeResponse>.Failure(priceResult.Error!);
        }

        Result<RoomType> roomTypeResult = hotel.AddRoomType(
            request.Name,
            request.Capacity,
            priceResult.Value!,
            request.Count,
            nowUtc: timeProvider.GetUtcNow());

        if (roomTypeResult.IsFailure)
        {
            return Result<RoomTypeResponse>.Failure(roomTypeResult.Error!);
        }

        RoomType roomType = roomTypeResult.Value!;
        await hotels.AddRoomTypeAsync(roomType, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result<RoomTypeResponse>.Success(roomType.ToResponse());
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.UniqueViolation)
        {
            return Result<RoomTypeResponse>.Failure(Error.Conflict(
                "Hotel.DuplicateRoomType",
                "Duplicate room type",
                $"A room type named '{roomType.Name}' already exists for this hotel."));
        }
    }

    public async Task<Result<RoomTypeResponse>> ChangeRoomTypePriceAsync(
        Guid hotelId,
        Guid roomTypeId,
        ChangeRoomTypePriceRequest request,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await hotels.GetByIdWithRoomTypesAsync(HotelId.From(hotelId), cancellationToken);
        if (hotel is null)
        {
            return Result<RoomTypeResponse>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{hotelId}' was not found."));
        }

        Result<Money> priceResult = Money.Create(request.PricePerNight);
        if (priceResult.IsFailure)
        {
            return Result<RoomTypeResponse>.Failure(priceResult.Error!);
        }

        Result<RoomType> changeResult = hotel.ChangeRoomTypePrice(
            RoomTypeId.From(roomTypeId),
            priceResult.Value!,
            timeProvider.GetUtcNow());

        if (changeResult.IsFailure)
        {
            return Result<RoomTypeResponse>.Failure(changeResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<RoomTypeResponse>.Success(changeResult.Value!.ToResponse());
    }
}
