namespace BookingHub.Domain.Entities;

public class Hotel
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string City { get; set; }
    public required string Address { get; set; }
    public int Stars { get; set; }
    public string? Description { get; set; }
    public ICollection<RoomType> RoomTypes { get; set; } = [];
}
