using System.Data;
using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BookingHub.Infrastructure.Data.Read;

public sealed class HotelReadRepository(
    AppDbContext dbContext,
    IPricingPolicy pricingPolicy) : IHotelReadRepository
{
    public async Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Hotels
            .AsNoTracking()
            .OrderBy(h => h.Name)
            .Select(h => new HotelResponse(
                h.Id.Value,
                h.Name,
                h.Address.City,
                h.Address.Street,
                h.Stars,
                h.Description))
            .ToListAsync(cancellationToken);

    public Task<HotelResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        HotelId hotelId = HotelId.From(id);

        return dbContext.Hotels
            .AsNoTracking()
            .Where(h => h.Id == hotelId)
            .Select(h => new HotelResponse(
                h.Id.Value,
                h.Name,
                h.Address.City,
                h.Address.Street,
                h.Stars,
                h.Description))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoomTypeResponse>?> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default)
    {
        HotelId hid = HotelId.From(hotelId);

        bool hotelExists = await dbContext.Hotels
            .AsNoTracking()
            .AnyAsync(h => h.Id == hid, cancellationToken);

        if (!hotelExists)
        {
            return null;
        }

        return await dbContext.RoomTypes
            .AsNoTracking()
            .Where(rt => rt.HotelId == hid)
            .OrderBy(rt => rt.PricePerNight.Amount)
            .ThenBy(rt => rt.Name)
            .Select(rt => new RoomTypeResponse(
                rt.Id.Value,
                rt.HotelId.Value,
                rt.Name,
                rt.Capacity,
                rt.PricePerNight.Amount,
                rt.Count,
                rt.PricePerNight.Currency))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken = default)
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

        // Use a RepeatableRead MVCC snapshot so count, page items, and room inventories
        // observe a consistent point-in-time view under concurrent booking traffic.
        await using IDbContextTransaction? snapshot =
            hasDateRange && dbContext.Database.CurrentTransaction is null
                ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;

        IQueryable<Hotel> query = dbContext.Hotels.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.City))
        {
            string cityFilter = request.City.Trim().ToLower();
            query = query.Where(h => h.Address.City.ToLower().Contains(cityFilter));
        }

        if (stay is not null)
        {
            DateOnly from = stay.CheckIn;
            DateOnly to = stay.CheckOut;

            query = query.Where(h => h.RoomTypes.Any(rt =>
                rt.Capacity >= guests &&
                rt.Count > 0 &&
                !dbContext.RoomInventories.Any(inv =>
                    inv.RoomTypeId == rt.Id &&
                    inv.Date >= from &&
                    inv.Date < to &&
                    inv.ReservedCount >= inv.TotalCount)));
        }
        else
        {
            query = query.Where(h => h.RoomTypes.Any(rt =>
                rt.Capacity >= guests && rt.Count > 0));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            if (snapshot is not null)
            {
                await snapshot.CommitAsync(cancellationToken);
            }

            return new PagedResponse<HotelSearchItemResponse>([], page, pageSize, 0, 0);
        }

        var hotelRows = await query
            .OrderByDescending(h => h.Stars)
            .ThenBy(h => h.Name)
            .ThenBy(h => h.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(h => new
            {
                h.Id,
                h.Name,
                h.Address.City,
                h.Address.Street,
                h.Stars,
                h.Description,
                RoomTypes = h.RoomTypes
                    .Where(rt => rt.Capacity >= guests && rt.Count > 0)
                    .OrderBy(rt => rt.PricePerNight.Amount)
                    .ThenBy(rt => rt.Name)
                    .Select(rt => new
                    {
                        rt.Id,
                        rt.Name,
                        rt.Capacity,
                        PricePerNight = rt.PricePerNight.Amount,
                        Currency = rt.PricePerNight.Currency,
                        rt.Count
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        Dictionary<RoomTypeId, Dictionary<DateOnly, int>> availableByRoomTypeAndDate = new();
        if (stay is not null && hotelRows.Count > 0)
        {
            DateOnly from = stay.CheckIn;
            DateOnly to = stay.CheckOut;
            List<RoomTypeId> roomTypeIds = hotelRows
                .SelectMany(h => h.RoomTypes.Select(rt => rt.Id))
                .ToList();

            if (roomTypeIds.Count > 0)
            {
                var inventories = await dbContext.RoomInventories
                    .AsNoTracking()
                    .Where(inv =>
                        roomTypeIds.Contains(inv.RoomTypeId) &&
                        inv.Date >= from &&
                        inv.Date < to)
                    .Select(inv => new
                    {
                        inv.RoomTypeId,
                        inv.Date,
                        AvailableCount = inv.TotalCount - inv.ReservedCount
                    })
                    .ToListAsync(cancellationToken);

                availableByRoomTypeAndDate = inventories
                    .GroupBy(inv => inv.RoomTypeId)
                    .ToDictionary(
                        group => group.Key,
                        group => group.ToDictionary(inv => inv.Date, inv => inv.AvailableCount));
            }
        }

        if (snapshot is not null)
        {
            await snapshot.CommitAsync(cancellationToken);
        }

        List<HotelSearchItemResponse> items = new(hotelRows.Count);
        foreach (var hotel in hotelRows)
        {
            List<AvailableRoomTypeResponse> availableRooms = [];

            foreach (var rt in hotel.RoomTypes
                .OrderBy(rt => rt.PricePerNight)
                .ThenBy(rt => rt.Name))
            {
                int availableCount;
                decimal? totalPrice;

                if (stay is not null)
                {
                    availableByRoomTypeAndDate.TryGetValue(rt.Id, out Dictionary<DateOnly, int>? invByDate);
                    availableCount = stay.EnumerateNights().Min(date =>
                        invByDate is not null && invByDate.TryGetValue(date, out int invAvailable)
                            ? invAvailable
                            : rt.Count);

                    if (availableCount <= 0)
                    {
                        continue;
                    }

                    totalPrice = pricingPolicy
                        .CalculateTotalPrice(Money.Of(rt.PricePerNight, rt.Currency), stay)
                        .Amount;
                }
                else
                {
                    availableCount = rt.Count;
                    if (availableCount <= 0)
                    {
                        continue;
                    }

                    totalPrice = null;
                }

                availableRooms.Add(new AvailableRoomTypeResponse(
                    rt.Id.Value,
                    rt.Name,
                    rt.Capacity,
                    rt.PricePerNight,
                    availableCount,
                    totalPrice,
                    rt.Currency));
            }

            if (availableRooms.Count == 0)
            {
                continue;
            }

            items.Add(new HotelSearchItemResponse(
                hotel.Id.Value,
                hotel.Name,
                hotel.City,
                hotel.Street,
                hotel.Stars,
                hotel.Description,
                availableRooms));
        }

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResponse<HotelSearchItemResponse>(items, page, pageSize, totalCount, totalPages);
    }
}
