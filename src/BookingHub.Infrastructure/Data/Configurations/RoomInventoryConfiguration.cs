using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Infrastructure.Data.Configurations;

public sealed class RoomInventoryConfiguration : IEntityTypeConfiguration<RoomInventory>
{
    public void Configure(EntityTypeBuilder<RoomInventory> builder)
    {
        builder.ToTable("room_inventories", table =>
        {
            table.HasCheckConstraint("CK_room_inventories_total", "\"TotalCount\" >= 0");
            table.HasCheckConstraint("CK_room_inventories_reserved", "\"ReservedCount\" >= 0");
            table.HasCheckConstraint("CK_room_inventories_bounds", "\"ReservedCount\" <= \"TotalCount\"");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, value => RoomInventoryId.From(value))
            .ValueGeneratedNever();

        builder.Property(x => x.RoomTypeId)
            .HasConversion(id => id.Value, value => RoomTypeId.From(value))
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(x => x.Date)
            .IsRequired();

        builder.Property(x => x.TotalCount)
            .IsRequired();

        builder.Property(x => x.ReservedCount)
            .IsRequired();

        builder.HasIndex(x => new { x.RoomTypeId, x.Date })
            .IsUnique();

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Optimistic concurrency backed by PostgreSQL's system xmin column.
        builder.Property(x => x.Version)
            .IsRowVersion();

        builder.Ignore(x => x.AvailableCount);
        builder.Ignore(x => x.DomainEvents);
    }
}
