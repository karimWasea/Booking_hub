using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Policies;

public interface IPricingPolicy
{
    Money CalculateTotalPrice(Money basePricePerNight, DateRange stay);
}
