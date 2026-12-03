using BookingHub.Modules.Booking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Infrastructure.Data;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public const string SchemaName = "booking";

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();
    public DbSet<RoomInventory> RoomInventories => Set<RoomInventory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
