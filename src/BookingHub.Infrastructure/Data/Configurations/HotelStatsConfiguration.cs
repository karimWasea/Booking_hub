using BookingHub.Domain.Entities;
using BookingHub.Domain.ValueObjects;
using BookingHub.Infrastructure.Data.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Infrastructure.Data.Configurations;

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

        // Read model intentionally uses plain Guid rather than write-side HotelId;
        // the ON DELETE CASCADE foreign key to hotels("Id") is defined in the V4 migration.
        builder.Property(x => x.HotelId)
            .ValueGeneratedNever();

        builder.Property(x => x.HotelName)
            .IsRequired()
            .HasMaxLength(Hotel.MaxNameLength);

        builder.Property(x => x.City)
            .IsRequired()
            .HasMaxLength(Address.MaxCityLength);

        builder.Property(x => x.TotalBookings)
            .IsRequired();

        builder.Property(x => x.TotalRevenue)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.Currency)
            .IsRequired()
            .HasMaxLength(3)
            .HasDefaultValue(Money.DefaultCurrency);

        builder.Property(x => x.LastBookedAtUtc)
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .IsRequired();
    }
}
