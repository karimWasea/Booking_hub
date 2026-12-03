using BookingHub.Modules.Search.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Search.Infrastructure.Data;

public sealed class SearchDbContext(DbContextOptions<SearchDbContext> options) : DbContext(options)
{
    public const string SchemaName = "search";

    public DbSet<HotelListing> HotelListings => Set<HotelListing>();
    public DbSet<RoomTypeListing> RoomTypeListings => Set<RoomTypeListing>();
    public DbSet<RoomAvailabilityProjection> RoomAvailabilities => Set<RoomAvailabilityProjection>();
    public DbSet<HotelStats> HotelStats => Set<HotelStats>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SearchDbContext).Assembly);
    }
}
