using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Infrastructure.Data.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<BookingEntity>
{
    public void Configure(EntityTypeBuilder<BookingEntity> builder)
    {
        builder.ToTable("bookings", table =>
        {
            table.HasCheckConstraint("CK_bookings_dates", "\"CheckOut\" > \"CheckIn\"");
            table.HasCheckConstraint("CK_bookings_guests", "\"Guests\" >= 1");
            table.HasCheckConstraint("CK_bookings_total_price", "\"TotalPrice\" > 0");
        });

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Id)
            .HasConversion(id => id.Value, value => BookingId.From(value))
            .ValueGeneratedNever();

        builder.Property(b => b.TenantId)
            .IsRequired();

        builder.HasIndex(b => b.TenantId);

        builder.Property(b => b.HotelId)
            .HasConversion(id => id.Value, value => HotelRefId.From(value))
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(b => b.HotelName)
            .IsRequired()
            .HasMaxLength(BookingEntity.MaxHotelNameLength);

        builder.Property(b => b.HotelCity)
            .IsRequired()
            .HasMaxLength(BookingEntity.MaxHotelCityLength);

        builder.Property(b => b.RoomTypeId)
            .HasConversion(id => id.Value, value => RoomTypeRefId.From(value))
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(b => b.RoomTypeName)
            .IsRequired()
            .HasMaxLength(BookingEntity.MaxRoomTypeNameLength);

        builder.Property(b => b.GuestName)
            .IsRequired()
            .HasMaxLength(BookingEntity.MaxGuestNameLength);

        builder.Property(b => b.GuestEmail)
            .HasConversion(email => email.Value, value => Email.Of(value))
            .IsRequired()
            .HasMaxLength(Email.MaxLength);

        builder.OwnsOne(b => b.Stay, stay =>
        {
            stay.Property(s => s.CheckIn)
                .HasColumnName("CheckIn")
                .IsRequired();

            stay.Property(s => s.CheckOut)
                .HasColumnName("CheckOut")
                .IsRequired();

            stay.Ignore(s => s.Nights);

            stay.HasIndex(s => new { s.CheckIn, s.CheckOut });
        });

        builder.Navigation(b => b.Stay)
            .IsRequired();

        builder.Property(b => b.Guests)
            .IsRequired();

        builder.OwnsOne(b => b.PricePerNight, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("PricePerNightAmount")
                .HasPrecision(18, 2)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("PricePerNightCurrency")
                .HasMaxLength(3)
                .HasDefaultValue(Money.DefaultCurrency)
                .IsRequired();
        });

        builder.Navigation(b => b.PricePerNight)
            .IsRequired();

        builder.OwnsOne(b => b.TotalPrice, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("TotalPrice")
                .HasPrecision(18, 2)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("Currency")
                .HasMaxLength(3)
                .HasDefaultValue(Money.DefaultCurrency)
                .IsRequired();
        });

        builder.Navigation(b => b.TotalPrice)
            .IsRequired();

        builder.OwnsOne(b => b.CancellationFee, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("CancellationFee")
                .HasPrecision(18, 2);

            money.Property(m => m.Currency)
                .HasColumnName("CancellationFeeCurrency")
                .HasMaxLength(3);
        });

        builder.Property(b => b.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(b => b.CreatedAtUtc)
            .IsRequired();

        builder.Property(b => b.ConfirmedAtUtc);
        builder.Property(b => b.CancelledAtUtc);
        builder.Property(b => b.CompletedAtUtc);

        builder.HasIndex(b => b.HotelId);
        builder.HasIndex(b => b.RoomTypeId);

        builder.Ignore(b => b.DomainEvents);
    }
}
