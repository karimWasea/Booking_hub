namespace BookingHub.Domain.ValueObjects;

/// <summary>
/// A half-open date interval [CheckIn, CheckOut). A guest can check out on the
/// same day another guest checks in without the stays overlapping.
/// </summary>
public readonly record struct DateRange(DateOnly CheckIn, DateOnly CheckOut)
{
    public bool Overlaps(DateOnly checkIn, DateOnly checkOut) =>
        CheckIn < checkOut && CheckOut > checkIn;
}
