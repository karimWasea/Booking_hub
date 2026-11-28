using BookingHub.Domain.Entities;
using BookingHub.Domain.Events;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class HotelAggregateTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Address DefaultAddress = Address.Of("Paris", "10 Rue de Rivoli");

    [Fact]
    public void Create_Succeeds_AndRaisesHotelCreatedDomainEvent()
    {
        Result<Hotel> result = Hotel.Create(
            "  Grand Hotel  ",
            DefaultAddress,
            5,
            "  Luxury stay  ",
            nowUtc: Now);

        result.IsSuccess.ShouldBeTrue();
        Hotel hotel = result.Value!;
        hotel.Id.ShouldNotBe(HotelId.Empty);
        hotel.Name.ShouldBe("Grand Hotel");
        hotel.Address.ShouldBe(DefaultAddress);
        hotel.Stars.ShouldBe(5);
        hotel.Description.ShouldBe("Luxury stay");

        HotelCreatedDomainEvent ev = hotel.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<HotelCreatedDomainEvent>();
        ev.HotelId.ShouldBe(hotel.Id);
        ev.Name.ShouldBe("Grand Hotel");
        ev.City.ShouldBe("Paris");
        ev.OccurredAtUtc.ShouldBe(Now);
    }

    [Theory]
    [InlineData("", 4)]
    [InlineData("   ", 4)]
    [InlineData("Valid", 0)]
    [InlineData("Valid", 6)]
    public void Create_Fails_WhenInvariantsViolated(string name, int stars)
    {
        Result<Hotel> result = Hotel.Create(name, DefaultAddress, stars);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_Fails_WhenNameOrDescriptionExceedsMaxLength()
    {
        Hotel.Create(new string('a', 201), DefaultAddress, 4).IsFailure.ShouldBeTrue();
        Hotel.Create("Valid", DefaultAddress, 4, new string('d', 2001)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Rename_AndUpdateDetails_ModifyStateWhenValid()
    {
        Hotel hotel = Hotel.Create("Original", DefaultAddress, 3).Value!;

        hotel.Rename("  Updated Name  ").IsSuccess.ShouldBeTrue();
        hotel.Name.ShouldBe("Updated Name");
        hotel.Rename(" ").IsFailure.ShouldBeTrue();
        hotel.Name.ShouldBe("Updated Name");

        Address newAddress = Address.Of("Lyon", "5 Place Bellecour");
        hotel.UpdateDetails("Palace", newAddress, 5, "Refurbished").IsSuccess.ShouldBeTrue();
        hotel.Name.ShouldBe("Palace");
        hotel.Address.ShouldBe(newAddress);
        hotel.Stars.ShouldBe(5);
        hotel.Description.ShouldBe("Refurbished");

        hotel.UpdateDetails("Palace", newAddress, 6, null).IsFailure.ShouldBeTrue();
        hotel.Stars.ShouldBe(5);
    }

    [Fact]
    public void AddRoomType_AddsRoomType_RaisesEvent_AndRejectsCaseInsensitiveDuplicate()
    {
        Hotel hotel = Hotel.Create("Grand Hotel", DefaultAddress, 5, nowUtc: Now).Value!;
        hotel.ClearDomainEvents();

        Result<RoomType> first = hotel.AddRoomType("  Deluxe Suite ", 2, Money.Of(250m), 5, nowUtc: Now);
        first.IsSuccess.ShouldBeTrue();
        RoomType roomType = first.Value!;
        roomType.Name.ShouldBe("Deluxe Suite");
        roomType.HotelId.ShouldBe(hotel.Id);
        roomType.Hotel.ShouldBeSameAs(hotel);
        hotel.RoomTypes.Count.ShouldBe(1);

        RoomTypeAddedDomainEvent ev = hotel.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<RoomTypeAddedDomainEvent>();
        ev.HotelId.ShouldBe(hotel.Id);
        ev.RoomTypeId.ShouldBe(roomType.Id);
        ev.RoomTypeName.ShouldBe("Deluxe Suite");
        ev.Count.ShouldBe(5);

        Result<RoomType> duplicate = hotel.AddRoomType("deluxe suite", 2, Money.Of(300m), 2, nowUtc: Now);
        duplicate.IsFailure.ShouldBeTrue();
        duplicate.Error!.Type.ShouldBe(ErrorType.Conflict);
        duplicate.Error.Code.ShouldBe("Hotel.DuplicateRoomType");
        duplicate.Error.Title.ShouldBe("Duplicate room type");
        hotel.RoomTypes.Count.ShouldBe(1);
    }

    [Fact]
    public void AddRoomType_ValidatesCapacityPriceAndCount()
    {
        Hotel hotel = Hotel.Create("Grand Hotel", DefaultAddress, 5).Value!;

        hotel.AddRoomType("A", 0, Money.Of(100m), 1).IsFailure.ShouldBeTrue();
        hotel.AddRoomType("B", 21, Money.Of(100m), 1).IsFailure.ShouldBeTrue();
        hotel.AddRoomType("C", 2, Money.Zero(), 1).IsFailure.ShouldBeTrue();
        hotel.AddRoomType("D", 2, Money.Of(100m), 0).IsFailure.ShouldBeTrue();
        hotel.AddRoomType("E", 2, Money.Of(100m), 10_001).IsFailure.ShouldBeTrue();
        hotel.RoomTypes.ShouldBeEmpty();
    }

    [Fact]
    public void ChangeRoomTypePrice_UpdatesPrice_RaisesEvent_AndHandlesErrors()
    {
        Hotel hotel = Hotel.Create("Grand Hotel", DefaultAddress, 5, nowUtc: Now).Value!;
        RoomType roomType = hotel.AddRoomType("Standard", 2, Money.Of(150m), 10, nowUtc: Now).Value!;
        hotel.ClearDomainEvents();

        Money newPrice = Money.Of(185m);
        Result<RoomType> result = hotel.ChangeRoomTypePrice(roomType.Id, newPrice, Now);

        result.IsSuccess.ShouldBeTrue();
        roomType.PricePerNight.ShouldBe(newPrice);

        RoomTypePriceChangedDomainEvent ev = hotel.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<RoomTypePriceChangedDomainEvent>();
        ev.HotelId.ShouldBe(hotel.Id);
        ev.RoomTypeId.ShouldBe(roomType.Id);
        ev.OldPrice.ShouldBe(Money.Of(150m));
        ev.NewPrice.ShouldBe(newPrice);

        Result<RoomType> missing = hotel.ChangeRoomTypePrice(RoomTypeId.New(), Money.Of(200m), Now);
        missing.IsFailure.ShouldBeTrue();
        missing.Error!.Type.ShouldBe(ErrorType.NotFound);

        Result<RoomType> zeroPrice = hotel.ChangeRoomTypePrice(roomType.Id, Money.Zero(), Now);
        zeroPrice.IsFailure.ShouldBeTrue();
        zeroPrice.Error!.Type.ShouldBe(ErrorType.Validation);
    }
}
