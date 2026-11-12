using System.ComponentModel.DataAnnotations;
using BookingHub.Api.Entities;

namespace BookingHub.Api.Dtos;

public sealed record CreateBookingRequest
{
    public Guid RoomTypeId { get; init; }

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public required string GuestName { get; init; }

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public required string GuestEmail { get; init; }

    public DateOnly CheckIn { get; init; }
    public DateOnly CheckOut { get; init; }

    [Range(1, 20)]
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

internal static class BookingMappings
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
            booking.CheckOut.DayNumber - booking.CheckIn.DayNumber,
            booking.Guests,
            booking.TotalPrice,
            booking.Status,
            booking.CreatedAtUtc,
            booking.CancelledAtUtc);
}
