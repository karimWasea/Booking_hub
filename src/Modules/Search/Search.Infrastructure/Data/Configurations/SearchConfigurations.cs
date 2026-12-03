using BookingHub.Modules.Search.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Modules.Search.Infrastructure.Data.Configurations;

public sealed class HotelListingConfiguration : IEntityTypeConfiguration<HotelListing>
{
    public void Configure(EntityTypeBuilder<HotelListing> builder)
    {
        builder.ToTable("hotel_listings");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();

        builder.Property(h => h.Name).IsRequired().HasMaxLength(200);
        builder.Property(h => h.City).IsRequired().HasMaxLength(100);
        builder.Property(h => h.Address).IsRequired().HasMaxLength(300);
        builder.Property(h => h.Stars).IsRequired();
        builder.Property(h => h.Description).HasMaxLength(2000);

        builder.HasIndex(h => h.City);
    }
}

public sealed class RoomTypeListingConfiguration : IEntityTypeConfiguration<RoomTypeListing>
{
    public void Configure(EntityTypeBuilder<RoomTypeListing> builder)
    {
        builder.ToTable("room_type_listings");

        builder.HasKey(rt => rt.Id);
        builder.Property(rt => rt.Id).ValueGeneratedNever();

        builder.Property(rt => rt.HotelId).IsRequired();
        builder.Property(rt => rt.Name).IsRequired().HasMaxLength(100);
        builder.Property(rt => rt.Capacity).IsRequired();
        builder.Property(rt => rt.PricePerNight).HasPrecision(18, 2).IsRequired();
        builder.Property(rt => rt.Currency).IsRequired().HasMaxLength(3).HasDefaultValue("USD");
        builder.Property(rt => rt.Count).IsRequired();

        builder.HasIndex(rt => rt.HotelId);

        builder.HasOne(rt => rt.Hotel)
            .WithMany(h => h.RoomTypes)
            .HasForeignKey(rt => rt.HotelId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RoomAvailabilityProjectionConfiguration : IEntityTypeConfiguration<RoomAvailabilityProjection>
{
    public void Configure(EntityTypeBuilder<RoomAvailabilityProjection> builder)
    {
        builder.ToTable("room_availabilities", table =>
            table.HasCheckConstraint("CK_room_availabilities_reserved", "\"ReservedCount\" >= 0"));

        builder.HasKey(x => new { x.RoomTypeId, x.Date });

        builder.Property(x => x.RoomTypeId).ValueGeneratedNever();
        builder.Property(x => x.Date).IsRequired();
        builder.Property(x => x.ReservedCount).IsRequired();
    }
}

public sealed class HotelStatsConfiguration : IEntityTypeConfiguration<HotelStats>
{
    public void Configure(EntityTypeBuilder<HotelStats> builder)
    {
        builder.ToTable("hotel_stats", table =>
        {
            table.HasCheckConstraint("CK_hotel_stats_bookings", "\"TotalBookings\" >= 0");
            table.HasCheckConstraint("CK_hotel_stats_revenue", "\"TotalRevenue\" >= 0");
        });

        builder.HasKey(x => x.HotelId);
        builder.Property(x => x.HotelId).ValueGeneratedNever();
        builder.Property(x => x.HotelName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.City).IsRequired().HasMaxLength(100);
        builder.Property(x => x.TotalBookings).IsRequired();
        builder.Property(x => x.TotalRevenue).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(3).HasDefaultValue("USD");
        builder.Property(x => x.LastBookedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
    }
}
