namespace BookingHub.Domain.Entities;

public class Booking
{
    public Guid Id { get; set; }
    public Guid RoomTypeId { get; set; }
    public required string GuestName { get; set; }
    public required string GuestEmail { get; set; }
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }
    public int Guests { get; set; }
    public decimal TotalPrice { get; set; }
    public BookingStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }

    public RoomType RoomType { get; set; } = null!;
}
