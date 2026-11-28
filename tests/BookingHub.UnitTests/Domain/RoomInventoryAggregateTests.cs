using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class RoomInventoryAggregateTests
{
    private static readonly DateOnly Night = new(2027, 3, 15);

    [Fact]
    public void Create_InitializesInventoryAndRejectsInvalidInputs()
    {
        RoomTypeId roomTypeId = RoomTypeId.New();

        Result<RoomInventory> result = RoomInventory.Create(roomTypeId, Night, totalCount: 5);
        result.IsSuccess.ShouldBeTrue();
        RoomInventory inventory = result.Value!;
        inventory.Id.ShouldNotBe(RoomInventoryId.Empty);
        inventory.RoomTypeId.ShouldBe(roomTypeId);
        inventory.Date.ShouldBe(Night);
        inventory.TotalCount.ShouldBe(5);
        inventory.ReservedCount.ShouldBe(0);
        inventory.AvailableCount.ShouldBe(5);

        RoomInventory.Create(roomTypeId, Night, totalCount: 0).IsSuccess.ShouldBeTrue();
        RoomInventory.Create(roomTypeId, Night, totalCount: -1).IsFailure.ShouldBeTrue();
        RoomInventory.Create(RoomTypeId.Empty, Night, totalCount: 5).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Reserve_DecrementsAvailability_AndRejectsOverbooking()
    {
        RoomInventory inventory = RoomInventory.Create(RoomTypeId.New(), Night, totalCount: 2).Value!;

        inventory.Reserve().IsSuccess.ShouldBeTrue();
        inventory.ReservedCount.ShouldBe(1);
        inventory.AvailableCount.ShouldBe(1);

        inventory.Reserve(1).IsSuccess.ShouldBeTrue();
        inventory.ReservedCount.ShouldBe(2);
        inventory.AvailableCount.ShouldBe(0);

        Result overbook = inventory.Reserve();
        overbook.IsFailure.ShouldBeTrue();
        overbook.Error!.Type.ShouldBe(ErrorType.Conflict);
        overbook.Error.Code.ShouldBe("Inventory.NoAvailability");
        overbook.Error.Title.ShouldBe("No rooms available");

        Result invalidQty = inventory.Reserve(0);
        invalidQty.IsFailure.ShouldBeTrue();
        invalidQty.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Release_RestoresAvailability_AndRejectsUnderflow()
    {
        RoomInventory inventory = RoomInventory.Create(RoomTypeId.New(), Night, totalCount: 3).Value!;
        inventory.Reserve(2).IsSuccess.ShouldBeTrue();

        inventory.Release().IsSuccess.ShouldBeTrue();
        inventory.ReservedCount.ShouldBe(1);
        inventory.AvailableCount.ShouldBe(2);

        Result overRelease = inventory.Release(2);
        overRelease.IsFailure.ShouldBeTrue();
        overRelease.Error!.Type.ShouldBe(ErrorType.Conflict);
        overRelease.Error.Code.ShouldBe("Inventory.NothingToRelease");

        Result invalidQty = inventory.Release(0);
        invalidQty.IsFailure.ShouldBeTrue();
        invalidQty.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void AdjustTotalCount_UpdatesTotal_AndRejectsBelowReserved()
    {
        RoomInventory inventory = RoomInventory.Create(RoomTypeId.New(), Night, totalCount: 5).Value!;
        inventory.Reserve(3).IsSuccess.ShouldBeTrue();

        inventory.AdjustTotalCount(8).IsSuccess.ShouldBeTrue();
        inventory.TotalCount.ShouldBe(8);
        inventory.AvailableCount.ShouldBe(5);

        inventory.AdjustTotalCount(3).IsSuccess.ShouldBeTrue();
        inventory.TotalCount.ShouldBe(3);
        inventory.AvailableCount.ShouldBe(0);

        Result belowReserved = inventory.AdjustTotalCount(2);
        belowReserved.IsFailure.ShouldBeTrue();
        belowReserved.Error!.Type.ShouldBe(ErrorType.Conflict);
        inventory.TotalCount.ShouldBe(3);

        Result negative = inventory.AdjustTotalCount(-1);
        negative.IsFailure.ShouldBeTrue();
        negative.Error!.Type.ShouldBe(ErrorType.Validation);
    }
}
