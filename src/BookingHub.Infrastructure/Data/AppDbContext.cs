using BookingHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Hotel>(entity =>
        {
            entity.ToTable("hotels", table =>
                table.HasCheckConstraint("CK_hotels_stars", "\"Stars\" >= 1 AND \"Stars\" <= 5"));

            entity.HasKey(h => h.Id);

            entity.Property(h => h.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(h => h.City)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(h => h.Address)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(h => h.Stars)
                .IsRequired();

            entity.Property(h => h.Description)
                .HasMaxLength(2000);
        });

        modelBuilder.Entity<RoomType>(entity =>
        {
            entity.ToTable("room_types", table =>
            {
                table.HasCheckConstraint("CK_room_types_capacity", "\"Capacity\" >= 1");
                table.HasCheckConstraint("CK_room_types_price", "\"PricePerNight\" > 0");
                table.HasCheckConstraint("CK_room_types_count", "\"Count\" >= 0");
            });

            entity.HasKey(rt => rt.Id);

            entity.Property(rt => rt.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(rt => rt.Capacity)
                .IsRequired();

            entity.Property(rt => rt.PricePerNight)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(rt => rt.Count)
                .IsRequired();

            entity.HasIndex(rt => new { rt.HotelId, rt.Name })
                .IsUnique();

            // RoomType is owned by Hotel (Cascade), while Booking -> RoomType uses Restrict so
            // deleting a hotel with existing bookings is blocked by both HotelService and the DB.
            entity.HasOne(rt => rt.Hotel)
                .WithMany(h => h.RoomTypes)
                .HasForeignKey(rt => rt.HotelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("bookings", table =>
            {
                table.HasCheckConstraint("CK_bookings_dates", "\"CheckOut\" > \"CheckIn\"");
                table.HasCheckConstraint("CK_bookings_guests", "\"Guests\" >= 1");
                table.HasCheckConstraint("CK_bookings_total_price", "\"TotalPrice\" > 0");
            });

            entity.HasKey(b => b.Id);

            entity.Property(b => b.GuestName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(b => b.GuestEmail)
                .IsRequired()
                .HasMaxLength(254);

            entity.Property(b => b.TotalPrice)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(b => b.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasIndex(b => new { b.RoomTypeId, b.CheckIn, b.CheckOut });

            entity.HasOne(b => b.RoomType)
                .WithMany(rt => rt.Bookings)
                .HasForeignKey(b => b.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
