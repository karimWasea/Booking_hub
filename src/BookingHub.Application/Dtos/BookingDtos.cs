using BookingHub.Domain.Entities;
using BookingHub.Domain.Services;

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
    DateTimeOffset? CancelledAtUtc);

public static class BookingMappings
{
    public static BookingResponse ToResponse(this Booking booking, Hotel hotel, RoomType roomType) =>
        new(
            booking.Id,
            hotel.Id,
            hotel.Name,
            roomType.Id,
            roomType.Name,
            booking.GuestName,
            booking.GuestEmail,
            booking.CheckIn,
            booking.CheckOut,
            BookingPolicy.CalculateNights(booking.CheckIn, booking.CheckOut),
            booking.Guests,
            booking.TotalPrice,
            booking.Status,
            booking.CreatedAtUtc,
            booking.CancelledAtUtc);
}
