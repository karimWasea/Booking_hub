using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Services;

public static class RoomAvailability
{
    public static int GetMaxOccupiedRooms(
        DateRange stay,
        IReadOnlyCollection<DateRange> overlappingBookings)
    {
        ArgumentNullException.ThrowIfNull(stay);
        return GetMaxOccupiedRooms(stay.CheckIn, stay.CheckOut, overlappingBookings);
    }

    public static int GetMaxOccupiedRooms(
        DateOnly checkIn,
        DateOnly checkOut,
        IReadOnlyCollection<DateRange> overlappingBookings)
    {
        DateRange stay = DateRange.Of(checkIn, checkOut);
        ArgumentNullException.ThrowIfNull(overlappingBookings);

        if (overlappingBookings.Count == 0)
        {
            return 0;
        }

        int maxOccupied = 0;
        foreach (DateOnly day in overlappingBookings
            .Select(b => b.CheckIn)
            .Where(d => d >= stay.CheckIn && d < stay.CheckOut)
            .Prepend(stay.CheckIn)
            .Distinct())
        {
            int occupied = overlappingBookings.Count(b => b.CheckIn <= day && day < b.CheckOut);
            if (occupied > maxOccupied)
            {
                maxOccupied = occupied;
            }
        }

        return maxOccupied;
    }
}
