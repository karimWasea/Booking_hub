using BookingHub.Domain.Entities;

namespace BookingHub.Domain.Services;

public enum CancellationFailure
{
    None,
    AlreadyCancelled,
    CancellationWindowClosed
}

/// <summary>
/// Pure booking rules that do not depend on EF Core, HTTP or configuration.
/// </summary>
public static class BookingPolicy
{
    public static int CalculateNights(DateOnly checkIn, DateOnly checkOut)
    {
        int nights = checkOut.DayNumber - checkIn.DayNumber;
        if (nights <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(checkOut),
                "Check-out must be after check-in.");
        }

        return nights;
    }

    public static decimal CalculateTotalPrice(DateOnly checkIn, DateOnly checkOut, decimal pricePerNight)
    {
        if (pricePerNight <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pricePerNight),
                "Price per night must be positive.");
        }

        return CalculateNights(checkIn, checkOut) * pricePerNight;
    }

    public static bool IsWithinMaxNights(DateOnly checkIn, DateOnly checkOut, int maxNights)
    {
        if (maxNights <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxNights));
        }

        return CalculateNights(checkIn, checkOut) <= maxNights;
    }

    /// <summary>
    /// Cancellation closes <paramref name="cancellationHours"/> hours before the
    /// end of the check-in day. With 0 the whole check-in day is still cancellable,
    /// which preserves the V1 rule; with 24 the window closes at the start of the
    /// check-in day.
    /// </summary>
    public static CancellationFailure GetCancellationFailure(
        BookingStatus status,
        DateOnly checkIn,
        DateTimeOffset now,
        int cancellationHours)
    {
        if (cancellationHours < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cancellationHours));
        }

        if (status == BookingStatus.Cancelled)
        {
            return CancellationFailure.AlreadyCancelled;
        }

        DateTimeOffset checkInDayStart = new(checkIn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        DateTimeOffset deadline = checkInDayStart.AddDays(1).AddHours(-cancellationHours);

        return now >= deadline
            ? CancellationFailure.CancellationWindowClosed
            : CancellationFailure.None;
    }
}
