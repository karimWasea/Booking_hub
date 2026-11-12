using BookingHub.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Hotel> Hotels => Set<Hotel>();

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
    }
}
