using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Contracts;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Catalog.Infrastructure.Data.Repositories;

public sealed class HotelReadRepository(CatalogDbContext dbContext) : IHotelReadRepository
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

    public Task<CatalogRoomTypeDto?> GetCatalogRoomTypeAsync(
        Guid roomTypeId,
        CancellationToken cancellationToken = default)
    {
        RoomTypeId rtId = RoomTypeId.From(roomTypeId);

        return dbContext.RoomTypes
            .AsNoTracking()
            .Where(rt => rt.Id == rtId)
            .Select(rt => new CatalogRoomTypeDto(
                rt.Id.Value,
                rt.HotelId.Value,
                rt.Hotel.Name,
                rt.Hotel.Address.City,
                rt.Name,
                rt.Capacity,
                rt.PricePerNight.Amount,
                rt.PricePerNight.Currency,
                rt.Count))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<CatalogHotelSummaryDto?> GetCatalogHotelSummaryAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default)
    {
        HotelId hid = HotelId.From(hotelId);

        return dbContext.Hotels
            .AsNoTracking()
            .Where(h => h.Id == hid)
            .Select(h => new CatalogHotelSummaryDto(
                h.Id.Value,
                h.Name,
                h.Address.City,
                h.Address.Street,
                h.Stars,
                h.Description))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogHotelSnapshotDto>> GetAllHotelSnapshotsAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.Hotels
            .AsNoTracking()
            .OrderBy(h => h.Name)
            .Select(h => new CatalogHotelSnapshotDto(
                h.Id.Value,
                h.Name,
                h.Address.City,
                h.Address.Street,
                h.Stars,
                h.Description,
                h.RoomTypes
                    .OrderBy(rt => rt.PricePerNight.Amount)
                    .ThenBy(rt => rt.Name)
                    .Select(rt => new CatalogRoomTypeSnapshotDto(
                        rt.Id.Value,
                        rt.Name,
                        rt.Capacity,
                        rt.PricePerNight.Amount,
                        rt.PricePerNight.Currency,
                        rt.Count))
                    .ToList()))
            .ToListAsync(cancellationToken);
}
