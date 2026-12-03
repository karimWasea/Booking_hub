using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Policies;
using BookingHub.Modules.Booking.Domain.ValueObjects;

namespace BookingHub.Modules.Booking.Domain.Services;

public enum CancellationFailure
{
    None,
    AlreadyCancelled,
    AlreadyCompleted,
    CancellationWindowClosed
}

public static class BookingPolicy
{
    public static int CalculateNights(DateOnly checkIn, DateOnly checkOut) =>
        DateRange.Of(checkIn, checkOut).Nights;

    public static decimal CalculateTotalPrice(DateOnly checkIn, DateOnly checkOut, decimal pricePerNight)
    {
        if (pricePerNight <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pricePerNight),
                "Price per night must be positive.");
        }

        return CalculateNights(checkIn, checkOut) * pricePerNight;
    }

    public static bool IsWithinMaxNights(DateOnly checkIn, DateOnly checkOut, int maxNights)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxNights);

        return CalculateNights(checkIn, checkOut) <= maxNights;
    }

    public static DateTimeOffset GetCancellationDeadline(DateOnly checkIn, int cancellationHours) =>
        new StandardCancellationPolicy(cancellationCutoffHours: cancellationHours)
            .GetCancellationDeadline(checkIn);

    public static CancellationFailure GetCancellationFailure(
        BookingStatus status,
        DateOnly checkIn,
        DateTimeOffset now,
        int cancellationHours)
    {
        DateTimeOffset deadline = GetCancellationDeadline(checkIn, cancellationHours);

        if (status == BookingStatus.Cancelled)
        {
            return CancellationFailure.AlreadyCancelled;
        }

        if (status == BookingStatus.Completed)
        {
            return CancellationFailure.AlreadyCompleted;
        }

        return now >= deadline
            ? CancellationFailure.CancellationWindowClosed
            : CancellationFailure.None;
    }
}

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
