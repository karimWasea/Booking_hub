using System.Data;
using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Search.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BookingHub.Modules.Search.Infrastructure.Data.Repositories;

public sealed class HotelSearchReadRepository(SearchDbContext dbContext) : ISearchReadRepository
{
    public async Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken = default)
    {
        int guests = request.Guests ?? 1;
        int page = request.Page ?? 1;
        int pageSize = request.PageSize ?? 10;
        bool hasDateRange = request.CheckIn.HasValue && request.CheckOut.HasValue;

        if (hasDateRange && request.CheckOut!.Value <= request.CheckIn!.Value)
        {
            return new PagedResponse<HotelSearchItemResponse>([], page, pageSize, 0, 0);
        }

        await using IDbContextTransaction? snapshot =
            hasDateRange && dbContext.Database.CurrentTransaction is null
                ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;

        IQueryable<HotelListing> query = dbContext.HotelListings.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.City))
        {
            string cityFilter = request.City.Trim().ToLower();
            query = query.Where(h => h.City.ToLower().Contains(cityFilter));
        }

        if (hasDateRange)
        {
            DateOnly from = request.CheckIn!.Value;
            DateOnly to = request.CheckOut!.Value;

            query = query.Where(h => h.RoomTypes.Any(rt =>
                rt.Capacity >= guests &&
                rt.Count > 0 &&
                !dbContext.RoomAvailabilities.Any(avail =>
                    avail.RoomTypeId == rt.Id &&
                    avail.Date >= from &&
                    avail.Date < to &&
                    avail.ReservedCount >= rt.Count)));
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
                h.City,
                h.Address,
                h.Stars,
                h.Description,
                RoomTypes = h.RoomTypes
                    .Where(rt => rt.Capacity >= guests && rt.Count > 0)
                    .OrderBy(rt => rt.PricePerNight)
                    .ThenBy(rt => rt.Name)
                    .Select(rt => new
                    {
                        rt.Id,
                        rt.Name,
                        rt.Capacity,
                        rt.PricePerNight,
                        rt.Currency,
                        rt.Count
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        Dictionary<Guid, Dictionary<DateOnly, int>> reservedByRoomTypeAndDate = new();
        if (hasDateRange && hotelRows.Count > 0)
        {
            DateOnly from = request.CheckIn!.Value;
            DateOnly to = request.CheckOut!.Value;
            List<Guid> roomTypeIds = hotelRows
                .SelectMany(h => h.RoomTypes.Select(rt => rt.Id))
                .ToList();

            if (roomTypeIds.Count > 0)
            {
                var projections = await dbContext.RoomAvailabilities
                    .AsNoTracking()
                    .Where(a =>
                        roomTypeIds.Contains(a.RoomTypeId) &&
                        a.Date >= from &&
                        a.Date < to)
                    .Select(a => new { a.RoomTypeId, a.Date, a.ReservedCount })
                    .ToListAsync(cancellationToken);

                reservedByRoomTypeAndDate = projections
                    .GroupBy(a => a.RoomTypeId)
                    .ToDictionary(
                        group => group.Key,
                        group => group.ToDictionary(a => a.Date, a => a.ReservedCount));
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

                if (hasDateRange)
                {
                    DateOnly checkIn = request.CheckIn!.Value;
                    DateOnly checkOut = request.CheckOut!.Value;
                    reservedByRoomTypeAndDate.TryGetValue(rt.Id, out Dictionary<DateOnly, int>? reservedByDate);

                    availableCount = int.MaxValue;
                    for (DateOnly day = checkIn; day < checkOut; day = day.AddDays(1))
                    {
                        int reserved = reservedByDate is not null && reservedByDate.TryGetValue(day, out int count)
                            ? count
                            : 0;
                        int nightAvailable = Math.Max(0, rt.Count - reserved);
                        if (nightAvailable < availableCount)
                        {
                            availableCount = nightAvailable;
                        }
                    }

                    if (availableCount <= 0)
                    {
                        continue;
                    }

                    totalPrice = StayPriceCalculator.CalculateTotalPrice(rt.PricePerNight, checkIn, checkOut);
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
                    rt.Id,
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
                hotel.Id,
                hotel.Name,
                hotel.City,
                hotel.Address,
                hotel.Stars,
                hotel.Description,
                availableRooms));
        }

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResponse<HotelSearchItemResponse>(items, page, pageSize, totalCount, totalPages);
    }
}
