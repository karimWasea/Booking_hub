using BookingHub.Domain.Identifiers;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class TypedIdsTests
{
    [Fact]
    public void TypedIds_New_CreatesNonEmptyUniqueValues()
    {
        HotelId hotel1 = HotelId.New();
        HotelId hotel2 = HotelId.New();
        RoomTypeId roomType = RoomTypeId.New();
        BookingId booking = BookingId.New();
        RoomInventoryId inventory = RoomInventoryId.New();

        hotel1.ShouldNotBe(HotelId.Empty);
        hotel1.ShouldNotBe(hotel2);
        roomType.ShouldNotBe(RoomTypeId.Empty);
        booking.ShouldNotBe(BookingId.Empty);
        inventory.ShouldNotBe(RoomInventoryId.Empty);
    }

    [Fact]
    public void TypedIds_From_RoundTripsGuidAndToString()
    {
        Guid guid = Guid.Parse("0196f1d4-2c1e-7b2a-9e8c-123456789abc");

        HotelId hotelId = HotelId.From(guid);
        RoomTypeId roomTypeId = RoomTypeId.From(guid);
        BookingId bookingId = BookingId.From(guid);
        RoomInventoryId inventoryId = RoomInventoryId.From(guid);

        hotelId.Value.ShouldBe(guid);
        hotelId.ToString().ShouldBe(guid.ToString());
        hotelId.ShouldBe(new HotelId(guid));

        roomTypeId.Value.ShouldBe(guid);
        roomTypeId.ToString().ShouldBe(guid.ToString());

        bookingId.Value.ShouldBe(guid);
        bookingId.ToString().ShouldBe(guid.ToString());

        inventoryId.Value.ShouldBe(guid);
        inventoryId.ToString().ShouldBe(guid.ToString());
    }

    [Fact]
    public void TypedIds_Empty_WrapsGuidEmpty()
    {
        HotelId.Empty.Value.ShouldBe(Guid.Empty);
        RoomTypeId.Empty.Value.ShouldBe(Guid.Empty);
        BookingId.Empty.Value.ShouldBe(Guid.Empty);
        RoomInventoryId.Empty.Value.ShouldBe(Guid.Empty);
    }
}
