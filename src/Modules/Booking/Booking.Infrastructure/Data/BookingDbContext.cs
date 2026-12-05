using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.Modules.Booking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Infrastructure.Data;

public sealed class BookingDbContext(
    DbContextOptions<BookingDbContext> options,
    ITenantContext tenantContext) : DbContext(options)
{
    public const string SchemaName = "booking";

    private readonly ITenantContext _tenantContext = tenantContext;

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();
    public DbSet<RoomInventory> RoomInventories => Set<RoomInventory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);

        // T57: EF Core global query filter enforcing tenant isolation on Bookings.
        modelBuilder.Entity<BookingEntity>()
            .HasQueryFilter(b => !_tenantContext.HasTenant || b.TenantId == _tenantContext.TenantId!.Value);
    }
}
