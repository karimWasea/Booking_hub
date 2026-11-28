using BookingHub.Domain.Policies;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class WeekendPricingPolicyTests
{
    private readonly WeekendPricingPolicy _policy = new();

    [Theory]
    [InlineData(2027, 1, 11, false)] // Monday
    [InlineData(2027, 1, 12, false)] // Tuesday
    [InlineData(2027, 1, 13, false)] // Wednesday
    [InlineData(2027, 1, 14, false)] // Thursday
    [InlineData(2027, 1, 15, true)]  // Friday
    [InlineData(2027, 1, 16, true)]  // Saturday
    [InlineData(2027, 1, 17, false)] // Sunday
    public void IsWeekendNight_OnlyFlagsFridayAndSaturday(int year, int month, int day, bool expected)
    {
        WeekendPricingPolicy.IsWeekendNight(new DateOnly(year, month, day)).ShouldBe(expected);
    }

    [Fact]
    public void CalculateTotalPrice_UsesBasePriceForWeekdays()
    {
        // Mon Jan 11 -> Thu Jan 14 (Mon, Tue, Wed = 3 weekday nights)
        DateRange stay = DateRange.Of(new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 14));
        Money basePrice = Money.Of(100m, "USD");

        Money total = _policy.CalculateTotalPrice(basePrice, stay);

        total.ShouldBe(Money.Of(300m, "USD"));
    }

    [Fact]
    public void CalculateTotalPrice_AppliesTwentyPercentSurchargeToFridayAndSaturday()
    {
        // Thu Jan 14 -> Sun Jan 17 (Thu=100, Fri=120, Sat=120)
        DateRange stay = DateRange.Of(new DateOnly(2027, 1, 14), new DateOnly(2027, 1, 17));
        Money basePrice = Money.Of(100m, "EUR");

        Money total = _policy.CalculateTotalPrice(basePrice, stay);

        total.ShouldBe(Money.Of(340m, "EUR"));
    }

    [Fact]
    public void CalculateTotalPrice_RoundsEachWeekendNightAwayFromZero()
    {
        // Fri Jan 15 -> Sun Jan 17 (2 weekend nights at 99.99 * 1.20 = 119.988 -> 119.99 each)
        DateRange stay = DateRange.Of(new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 17));
        Money basePrice = Money.Of(99.99m, "USD");

        Money total = _policy.CalculateTotalPrice(basePrice, stay);

        total.ShouldBe(Money.Of(239.98m, "USD"));
    }
}
