using BookingHub.Modules.Booking.Domain.Policies;

namespace BookingHub.Modules.Booking.Application.Configuration;

public sealed class BookingOptions
{
    public const string SectionName = "Booking";

    public int MaxNights { get; init; } = 30;

    public int CancellationHours { get; init; } = 24;

    public int FreeCancellationHours { get; init; } = StandardCancellationPolicy.DefaultFreeCancellationHours;
}
