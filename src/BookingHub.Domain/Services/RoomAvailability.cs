using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Services;

public static class RoomAvailability
{
    public static int GetMaxOccupiedRooms(
        DateOnly checkIn,
        DateOnly checkOut,
        IReadOnlyCollection<DateRange> overlappingBookings)
    {
        if (overlappingBookings.Count == 0)
        {
            return 0;
        }

        int maxOccupied = 0;
        foreach (DateOnly day in overlappingBookings
            .Select(b => b.CheckIn)
            .Where(d => d >= checkIn && d < checkOut)
            .Prepend(checkIn)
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
