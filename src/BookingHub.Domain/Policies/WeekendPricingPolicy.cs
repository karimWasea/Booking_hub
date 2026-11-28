using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Policies;

public sealed class WeekendPricingPolicy : IPricingPolicy
{
    public const decimal WeekendSurchargeMultiplier = 1.20m;

    public static bool IsWeekendNight(DateOnly night) =>
        night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;

    public Money CalculateTotalPrice(Money basePricePerNight, DateRange stay)
    {
        ArgumentNullException.ThrowIfNull(basePricePerNight);
        ArgumentNullException.ThrowIfNull(stay);

        Money total = Money.Zero(basePricePerNight.Currency);
        foreach (DateOnly night in stay.EnumerateNights())
        {
            Money nightPrice = IsWeekendNight(night)
                ? basePricePerNight.Multiply(WeekendSurchargeMultiplier)
                : basePricePerNight;
            total += nightPrice;
        }

        return total;
    }
}
