using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Policies;

public sealed record CancellationEvaluation(
    bool IsAllowed,
    Money Fee,
    string? DenialCode = null,
    string? DenialTitle = null,
    string? DenialMessage = null);

public interface ICancellationPolicy
{
    CancellationEvaluation Evaluate(DateOnly checkIn, Money pricePerNight, DateTimeOffset nowUtc);
}
