using BookingHub.Domain.Entities;
using BookingHub.Infrastructure.Data.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<RoomInventory> RoomInventories => Set<RoomInventory>();
    public DbSet<HotelStats> HotelStats => Set<HotelStats>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
