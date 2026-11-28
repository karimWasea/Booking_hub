using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Policies;

public sealed class StandardCancellationPolicy : ICancellationPolicy
{
    public const int DefaultFreeCancellationHours = 48;

    private readonly int _freeCancellationHours;
    private readonly int _cancellationCutoffHours;

    public StandardCancellationPolicy(
        int freeCancellationHours = DefaultFreeCancellationHours,
        int cancellationCutoffHours = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(freeCancellationHours);
        ArgumentOutOfRangeException.ThrowIfNegative(cancellationCutoffHours);

        _freeCancellationHours = freeCancellationHours;
        _cancellationCutoffHours = cancellationCutoffHours;
    }

    public int FreeCancellationHours => _freeCancellationHours;

    public int CancellationCutoffHours => _cancellationCutoffHours;

    public DateTimeOffset GetCancellationDeadline(DateOnly checkIn) =>
        new DateTimeOffset(checkIn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            .AddDays(1)
            .AddHours(-_cancellationCutoffHours);

    public DateTimeOffset GetFreeCancellationDeadline(DateOnly checkIn) =>
        new DateTimeOffset(checkIn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            .AddHours(-_freeCancellationHours);

    public CancellationEvaluation Evaluate(DateOnly checkIn, Money pricePerNight, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(pricePerNight);

        DateTimeOffset cutoffDeadline = GetCancellationDeadline(checkIn);
        if (nowUtc >= cutoffDeadline)
        {
            if (_cancellationCutoffHours == 0)
            {
                return new CancellationEvaluation(
                    IsAllowed: false,
                    Fee: Money.Zero(pricePerNight.Currency),
                    DenialCode: "Booking.CancellationWindowClosed",
                    DenialTitle: "Cannot cancel booking after check-in",
                    DenialMessage: FormattableString.Invariant(
                        $"Booking cannot be cancelled after its check-in date ({checkIn:yyyy-MM-dd})."));
            }

            return new CancellationEvaluation(
                IsAllowed: false,
                Fee: Money.Zero(pricePerNight.Currency),
                DenialCode: "Booking.CancellationWindowClosed",
                DenialTitle: "Cancellation window closed",
                DenialMessage: FormattableString.Invariant(
                    $"Booking can no longer be cancelled; the cancellation deadline ({cutoffDeadline:yyyy-MM-dd HH:mm} UTC) has passed."));
        }

        DateTimeOffset freeDeadline = GetFreeCancellationDeadline(checkIn);
        if (nowUtc < freeDeadline)
        {
            return new CancellationEvaluation(
                IsAllowed: true,
                Fee: Money.Zero(pricePerNight.Currency));
        }

        return new CancellationEvaluation(
            IsAllowed: true,
            Fee: pricePerNight);
    }
}
