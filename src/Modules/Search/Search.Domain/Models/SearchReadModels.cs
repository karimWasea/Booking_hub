namespace BookingHub.Modules.Search.Domain.Models;

public sealed class HotelListing
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int Stars { get; set; }
    public string? Description { get; set; }
    public List<RoomTypeListing> RoomTypes { get; set; } = [];
}

public sealed class RoomTypeListing
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public decimal PricePerNight { get; set; }
    public string Currency { get; set; } = "USD";
    public int Count { get; set; }
    public HotelListing Hotel { get; set; } = null!;
}

public sealed class RoomAvailabilityProjection
{
    public Guid RoomTypeId { get; set; }
    public DateOnly Date { get; set; }
    public int ReservedCount { get; set; }
}

public sealed class HotelStats
{
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public int TotalBookings { get; set; }
    public decimal TotalRevenue { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTimeOffset LastBookedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public static class StayPriceCalculator
{
    public const decimal WeekendSurchargeMultiplier = 1.20m;

    public static bool IsWeekendNight(DateOnly night) =>
        night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;

    public static decimal CalculateTotalPrice(decimal basePricePerNight, DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
        {
            throw new ArgumentOutOfRangeException(nameof(checkOut), "Check-out date must be after check-in date.");
        }

        if (basePricePerNight < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(basePricePerNight), "Price per night cannot be negative.");
        }

        decimal total = 0m;
        for (DateOnly day = checkIn; day < checkOut; day = day.AddDays(1))
        {
            decimal nightPrice = IsWeekendNight(day)
                ? decimal.Round(basePricePerNight * WeekendSurchargeMultiplier, 2, MidpointRounding.AwayFromZero)
                : decimal.Round(basePricePerNight, 2, MidpointRounding.AwayFromZero);

            total = decimal.Round(total + nightPrice, 2, MidpointRounding.AwayFromZero);
        }

        return total;
    }
}
