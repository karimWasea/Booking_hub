using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.ValueObjects;
using Mediator;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Application.Abstractions;

public static class BookingModuleConstants
{
    public const string ModuleName = "Booking";
}

public interface IBookingCommand<out TResponse> : ICommand<TResponse>, IModuleCommand
{
    string IModuleCommand.ModuleName => BookingModuleConstants.ModuleName;
}

public interface IBookingUnitOfWork : IUnitOfWork;

public interface IBookingRepository
{
    Task<BookingEntity?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default);

    Task AddAsync(BookingEntity booking, CancellationToken cancellationToken = default);
}

public interface IRoomInventoryRepository
{
    Task<IReadOnlyList<RoomInventory>> GetForStayAsync(
        RoomTypeRefId roomTypeId,
        DateRange stay,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IEnumerable<RoomInventory> inventories,
        CancellationToken cancellationToken = default);
}

public interface IBookingReadRepository
{
    Task<BookingResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasBookingsForHotelAsync(Guid hotelId, CancellationToken cancellationToken = default);
}
