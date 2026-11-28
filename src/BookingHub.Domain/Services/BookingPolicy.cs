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
    /// Returns the UTC instant at which the cancellation window closes:
    /// <paramref name="cancellationHours"/> hours before the end of the check-in day.
    /// With 0 the whole check-in day is still cancellable (V1 rule); with 24 the
    /// window closes at 00:00 UTC on the check-in day.
    /// </summary>
    public static DateTimeOffset GetCancellationDeadline(DateOnly checkIn, int cancellationHours)
    {
        if (cancellationHours < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cancellationHours));
        }

        DateTimeOffset checkInDayStart = new(checkIn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return checkInDayStart.AddDays(1).AddHours(-cancellationHours);
    }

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

        return now >= deadline
            ? CancellationFailure.CancellationWindowClosed
            : CancellationFailure.None;
    }
}
