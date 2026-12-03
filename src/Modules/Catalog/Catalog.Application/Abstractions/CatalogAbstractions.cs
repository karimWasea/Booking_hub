using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.Modules.Catalog.Contracts;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Abstractions;

public static class CatalogModuleConstants
{
    public const string ModuleName = "Catalog";
}

public interface ICatalogCommand<out TResponse> : ICommand<TResponse>, IModuleCommand
{
    string IModuleCommand.ModuleName => CatalogModuleConstants.ModuleName;
}

public interface ICatalogUnitOfWork : IUnitOfWork;

public static class HotelCacheKeys
{
    public static string For(Guid hotelId) => $"catalog:hotels:{hotelId:D}";
}

public interface IHotelRepository
{
    Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken = default);

    Task<Hotel?> GetByIdWithRoomTypesForUpdateAsync(HotelId id, CancellationToken cancellationToken = default);

    Task AddAsync(Hotel hotel, CancellationToken cancellationToken = default);

    void Remove(Hotel hotel);
}

public interface IHotelReadRepository
{
    Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<HotelResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoomTypeResponse>?> GetRoomTypesAsync(Guid hotelId, CancellationToken cancellationToken = default);

    Task<CatalogRoomTypeDto?> GetCatalogRoomTypeAsync(Guid roomTypeId, CancellationToken cancellationToken = default);

    Task<CatalogHotelSummaryDto?> GetCatalogHotelSummaryAsync(Guid hotelId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogHotelSnapshotDto>> GetAllHotelSnapshotsAsync(CancellationToken cancellationToken = default);
}
