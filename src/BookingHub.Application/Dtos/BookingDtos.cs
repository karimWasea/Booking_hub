using BookingHub.Domain.Entities;

namespace BookingHub.Application.Dtos;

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
    BookingStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CancelledAtUtc,
    string Currency = "USD",
    decimal? CancellationFee = null,
    DateTimeOffset? ConfirmedAtUtc = null,
    DateTimeOffset? CompletedAtUtc = null);

public static class BookingMappings
{
    public static BookingResponse ToResponse(this Booking booking, Hotel hotel, RoomType roomType) =>
        new(
            booking.Id.Value,
            hotel.Id.Value,
            hotel.Name,
            roomType.Id.Value,
            roomType.Name,
            booking.GuestName,
            booking.GuestEmail.Value,
            booking.Stay.CheckIn,
            booking.Stay.CheckOut,
            booking.Stay.Nights,
            booking.Guests,
            booking.TotalPrice.Amount,
            booking.Status,
            booking.CreatedAtUtc,
            booking.CancelledAtUtc,
            booking.TotalPrice.Currency,
            booking.CancellationFee?.Amount,
            booking.ConfirmedAtUtc,
            booking.CompletedAtUtc);
}
