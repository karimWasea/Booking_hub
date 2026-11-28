using BookingHub.Domain.Services;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class RoomAvailabilityTests
{
    private static readonly DateOnly CheckIn = new(2027, 1, 10);
    private static readonly DateOnly CheckOut = new(2027, 1, 13);

    [Fact]
    public void GetMaxOccupiedRooms_ReturnsZero_WhenThereAreNoBookings()
    {
        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, []);

        occupied.ShouldBe(0);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsSingleOverlappingBooking()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 12))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsBothBookings_WhenTheyOverlap()
    {
        DateRange[] bookings =
        [
            new(new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 12)),
            new(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11))
        ];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(2);
    }

    [Fact]
    public void GetMaxOccupiedRooms_DoesNotDoubleCount_WhenStaysAreAdjacent()
    {
        DateRange[] bookings =
        [
            new(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11)),
            new(new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 12))
        ];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_ReturnsPeak_WhenBookingsOverlapPartially()
    {
        DateRange[] bookings =
        [
            new(new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 11)),
            new(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 13)),
            new(new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 15))
        ];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(2);
    }

    [Fact]
    public void GetMaxOccupiedRooms_IgnoresBookingsOutsideTheStay()
    {
        DateRange[] bookings =
        [
            new(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 5)),
            new(new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 22))
        ];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(0);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsBookingStartingMidStay()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 20))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsBookingEndingMidStay()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 11))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_HandlesAStayLongerThanTheBookings()
    {
        DateRange[] bookings =
        [
            new(new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 12)),
            new(new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 13))
        ];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(
            new DateOnly(2027, 1, 10),
            new DateOnly(2027, 1, 20),
            bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsCheckoutDayAsFree()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 10))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(0);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsCheckInDayAsOccupied()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 12))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }

    [Fact]
    public void GetMaxOccupiedRooms_CountsBookingsThatFullyContainTheStay()
    {
        DateRange[] bookings = [new(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31))];

        int occupied = RoomAvailability.GetMaxOccupiedRooms(CheckIn, CheckOut, bookings);

        occupied.ShouldBe(1);
    }
}
