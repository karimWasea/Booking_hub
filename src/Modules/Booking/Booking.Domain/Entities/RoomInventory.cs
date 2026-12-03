using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Domain.Identifiers;

namespace BookingHub.Modules.Booking.Domain.Entities;

public sealed class RoomInventory : AggregateRoot<RoomInventoryId>
{
    private RoomInventory()
    {
    }

    private RoomInventory(
        RoomInventoryId id,
        RoomTypeRefId roomTypeId,
        DateOnly date,
        int totalCount)
        : base(id)
    {
        RoomTypeId = roomTypeId;
        Date = date;
        TotalCount = totalCount;
        ReservedCount = 0;
    }

    public RoomTypeRefId RoomTypeId { get; private set; }

    public DateOnly Date { get; private set; }

    public int TotalCount { get; private set; }

    public int ReservedCount { get; private set; }

    public uint Version { get; private set; }

    public int AvailableCount => TotalCount - ReservedCount;

    public static Result<RoomInventory> Create(
        RoomTypeRefId roomTypeId,
        DateOnly date,
        int totalCount,
        RoomInventoryId? id = null)
    {
        if (id.HasValue && id.Value == RoomInventoryId.Empty)
        {
            return Result<RoomInventory>.Failure(Error.Validation(
                "Inventory.EmptyId",
                nameof(Id),
                "Room inventory ID cannot be empty."));
        }

        if (roomTypeId == RoomTypeRefId.Empty)
        {
            return Result<RoomInventory>.Failure(Error.Validation(
                "Inventory.EmptyRoomTypeId",
                nameof(RoomTypeId),
                "Room type ID is required."));
        }

        if (totalCount < 0)
        {
            return Result<RoomInventory>.Failure(Error.Validation(
                "Inventory.InvalidTotalCount",
                nameof(TotalCount),
                "Total room count cannot be negative."));
        }

        RoomInventoryId inventoryId = id ?? RoomInventoryId.New();
        return Result<RoomInventory>.Success(new RoomInventory(
            inventoryId,
            roomTypeId,
            date,
            totalCount));
    }

    public Result Reserve(int quantity = 1)
    {
        if (quantity < 1)
        {
            return Result.Failure(Error.Validation(
                "Inventory.InvalidQuantity",
                nameof(quantity),
                "Reservation quantity must be at least 1."));
        }

        if (AvailableCount < quantity)
        {
            return Result.Failure(Error.Conflict(
                "Inventory.NoAvailability",
                "No rooms available",
                FormattableString.Invariant(
                    $"Only {AvailableCount} room(s) available on {Date:yyyy-MM-dd}; cannot reserve {quantity}.")));
        }

        ReservedCount += quantity;
        return Result.Success();
    }

    public Result Release(int quantity = 1)
    {
        if (quantity < 1)
        {
            return Result.Failure(Error.Validation(
                "Inventory.InvalidQuantity",
                nameof(quantity),
                "Release quantity must be at least 1."));
        }

        if (ReservedCount < quantity)
        {
            return Result.Failure(Error.Conflict(
                "Inventory.NothingToRelease",
                "Cannot release inventory",
                FormattableString.Invariant(
                    $"Only {ReservedCount} room(s) reserved on {Date:yyyy-MM-dd}; cannot release {quantity}.")));
        }

        ReservedCount -= quantity;
        return Result.Success();
    }

    public Result AdjustTotalCount(int newTotalCount)
    {
        if (newTotalCount < 0)
        {
            return Result.Failure(Error.Validation(
                "Inventory.InvalidTotalCount",
                nameof(TotalCount),
                "Total room count cannot be negative."));
        }

        if (newTotalCount < ReservedCount)
        {
            return Result.Failure(Error.Conflict(
                "Inventory.BelowReservedCount",
                "Cannot reduce total count below reserved rooms",
                FormattableString.Invariant(
                    $"Cannot set total count to {newTotalCount} on {Date:yyyy-MM-dd} while {ReservedCount} room(s) are reserved.")));
        }

        TotalCount = newTotalCount;
        return Result.Success();
    }
}
