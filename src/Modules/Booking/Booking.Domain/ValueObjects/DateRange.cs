using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.Modules.Booking.Domain.ValueObjects;

/// <summary>
/// A half-open date interval [CheckIn, CheckOut). A guest can check out on the
/// same day another guest checks in without the stays overlapping.
/// </summary>
public sealed record DateRange
{
    private DateRange()
    {
    }

    private DateRange(DateOnly checkIn, DateOnly checkOut)
    {
        CheckIn = checkIn;
        CheckOut = checkOut;
    }

    public DateOnly CheckIn { get; private init; }

    public DateOnly CheckOut { get; private init; }

    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;

    public static Result<DateRange> Create(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
        {
            return Result<DateRange>.Failure(Error.Validation(
                "DateRange.Invalid",
                nameof(CheckOut),
                "Check-out date must be after check-in date."));
        }

        return Result<DateRange>.Success(new DateRange(checkIn, checkOut));
    }

    public static DateRange Of(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
        {
            throw new ArgumentOutOfRangeException(
                nameof(checkOut),
                "Check-out date must be after check-in date.");
        }

        return new DateRange(checkIn, checkOut);
    }

    public bool Overlaps(DateRange other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return CheckIn < other.CheckOut && CheckOut > other.CheckIn;
    }

    public IEnumerable<DateOnly> EnumerateNights()
    {
        for (DateOnly day = CheckIn; day < CheckOut; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    public override string ToString() => FormattableString.Invariant($"{CheckIn:yyyy-MM-dd}..{CheckOut:yyyy-MM-dd}");
}
