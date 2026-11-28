namespace BookingHub.Domain.Entities;

public class RoomType
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public required string Name { get; set; }
    public int Capacity { get; set; }
    public decimal PricePerNight { get; set; }
    public int Count { get; set; }

    public Hotel Hotel { get; set; } = null!;
    public ICollection<Booking> Bookings { get; set; } = [];
}
