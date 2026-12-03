using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Modules.Catalog.Infrastructure.Data.Configurations;

public sealed class HotelConfiguration : IEntityTypeConfiguration<Hotel>
{
    public void Configure(EntityTypeBuilder<Hotel> builder)
    {
        builder.ToTable("hotels", table =>
            table.HasCheckConstraint("CK_hotels_stars", "\"Stars\" >= 1 AND \"Stars\" <= 5"));

        builder.HasKey(h => h.Id);

        builder.Property(h => h.Id)
            .HasConversion(id => id.Value, value => HotelId.From(value))
            .ValueGeneratedNever();

        builder.Property(h => h.Name)
            .IsRequired()
            .HasMaxLength(Hotel.MaxNameLength);

        builder.Property(h => h.Stars)
            .IsRequired();

        builder.Property(h => h.Description)
            .HasMaxLength(Hotel.MaxDescriptionLength);

        builder.OwnsOne(h => h.Address, address =>
        {
            address.Property(a => a.City)
                .HasColumnName("City")
                .IsRequired()
                .HasMaxLength(Address.MaxCityLength);

            address.Property(a => a.Street)
                .HasColumnName("Address")
                .IsRequired()
                .HasMaxLength(Address.MaxStreetLength);
        });

        builder.Navigation(h => h.Address)
            .IsRequired();

        builder.Navigation(h => h.RoomTypes)
            .HasField("_roomTypes")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(h => h.DomainEvents);
    }
}
