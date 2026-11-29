using BookingHub.Domain.ValueObjects;

namespace BookingHub.Infrastructure.Data.ReadModels;

public sealed class HotelStats
{
    public Guid HotelId { get; set; }

    public string HotelName { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public int TotalBookings { get; set; }

    public decimal TotalRevenue { get; set; }

    public string Currency { get; set; } = Money.DefaultCurrency;

    public DateTimeOffset LastBookedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
