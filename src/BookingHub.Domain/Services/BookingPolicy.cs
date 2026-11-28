using BookingHub.Domain.Entities;
using BookingHub.Domain.Policies;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Services;

public enum CancellationFailure
{
    None,
    AlreadyCancelled,
    AlreadyCompleted,
    CancellationWindowClosed
}

/// <summary>
/// Pure booking rules that do not depend on EF Core, HTTP or configuration.
/// </summary>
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

    /// <summary>
    /// Returns the UTC instant at which the cancellation window closes:
    /// <paramref name="cancellationHours"/> hours before the end of the check-in day.
    /// With 0 the whole check-in day is still cancellable (V1 rule); with 24 the
    /// window closes at 00:00 UTC on the check-in day.
    /// </summary>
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
