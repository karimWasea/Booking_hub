namespace BookingHub.Modules.Booking.Contracts.Dtos;

public enum BookingStatusDto
{
    Pending = 0,
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3
}

public sealed record CreateBookingRequest
{
    public Guid RoomTypeId { get; init; }
    public required string GuestName { get; init; }
    public required string GuestEmail { get; init; }
    public DateOnly CheckIn { get; init; }
    public DateOnly CheckOut { get; init; }
    public int Guests { get; init; }
}

public sealed record BookingResponse(
    Guid Id,
    Guid HotelId,
    string HotelName,
    Guid RoomTypeId,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Nights,
    int Guests,
    decimal TotalPrice,
    BookingStatusDto Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CancelledAtUtc,
    string Currency = "USD",
    decimal? CancellationFee = null,
    DateTimeOffset? ConfirmedAtUtc = null,
    DateTimeOffset? CompletedAtUtc = null);
