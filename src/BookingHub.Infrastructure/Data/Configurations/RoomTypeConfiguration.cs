using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Infrastructure.Data.Configurations;

public sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("room_types", table =>
        {
            table.HasCheckConstraint("CK_room_types_capacity", "\"Capacity\" >= 1");
            table.HasCheckConstraint("CK_room_types_price", "\"PricePerNight\" > 0");
            table.HasCheckConstraint("CK_room_types_count", "\"Count\" >= 0");
        });

        builder.HasKey(rt => rt.Id);

        builder.Property(rt => rt.Id)
            .HasConversion(id => id.Value, value => RoomTypeId.From(value))
            .ValueGeneratedNever();

        builder.Property(rt => rt.HotelId)
            .HasConversion(id => id.Value, value => HotelId.From(value))
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(rt => rt.Name)
            .IsRequired()
            .HasMaxLength(RoomType.MaxNameLength);

        builder.Property(rt => rt.Capacity)
            .IsRequired();

        builder.Property(rt => rt.Count)
            .IsRequired();

        builder.OwnsOne(rt => rt.PricePerNight, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("PricePerNight")
                .HasPrecision(18, 2)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("Currency")
                .HasMaxLength(3)
                .HasDefaultValue(Money.DefaultCurrency)
                .IsRequired();
        });

        builder.Navigation(rt => rt.PricePerNight)
            .IsRequired();

        builder.HasIndex(rt => new { rt.HotelId, rt.Name })
            .IsUnique();

        // RoomType is owned by Hotel (Cascade), while Booking -> RoomType uses Restrict so
        // deleting a hotel with existing bookings is blocked by both HotelService and the DB.
        builder.HasOne(rt => rt.Hotel)
            .WithMany(h => h.RoomTypes)
            .HasForeignKey(rt => rt.HotelId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
