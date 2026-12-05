using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Notifications.Application.Abstractions;
using BookingHub.Modules.Notifications.Contracts;
using BookingHub.Modules.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookingHub.Modules.Notifications.Infrastructure.Data;

public sealed class NotificationsDbContext(
    DbContextOptions<NotificationsDbContext> options,
    ITenantContext tenantContext)
    : DbContext(options)
{
    public const string SchemaName = "notifications";

    private readonly ITenantContext _tenantContext = tenantContext;

    public DbSet<NotificationDelivery> Deliveries => Set<NotificationDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsDbContext).Assembly);

        // T57: EF Core global query filter enforcing tenant isolation on Deliveries.
        modelBuilder.Entity<NotificationDelivery>()
            .HasQueryFilter(d => !_tenantContext.HasTenant || d.TenantId == _tenantContext.TenantId!.Value);
    }
}

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("deliveries");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.TenantId).IsRequired();
        builder.Property(d => d.BookingId).IsRequired();
        builder.Property(d => d.RecipientEmail).IsRequired().HasMaxLength(NotificationDelivery.MaxRecipientLength);
        builder.Property(d => d.NotificationType).IsRequired().HasMaxLength(NotificationDelivery.MaxTypeLength);
        builder.Property(d => d.Subject).IsRequired().HasMaxLength(NotificationDelivery.MaxSubjectLength);
        builder.Property(d => d.Body).IsRequired().HasMaxLength(4000);
        builder.Property(d => d.Status).IsRequired().HasMaxLength(NotificationDelivery.MaxStatusLength);
        builder.Property(d => d.SentAtUtc).IsRequired();

        builder.HasIndex(d => d.TenantId);
        builder.HasIndex(d => d.BookingId);
    }
}

public sealed class NotificationDeliveryRepository(NotificationsDbContext dbContext)
    : INotificationDeliveryRepository
{
    public async Task AddAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default) =>
        await dbContext.Deliveries.AddAsync(delivery, cancellationToken);

    public async Task<IReadOnlyList<NotificationDeliveryDto>> GetByBookingIdAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Deliveries
            .AsNoTracking()
            .Where(d => d.BookingId == bookingId)
            .OrderBy(d => d.SentAtUtc)
            .Select(d => new NotificationDeliveryDto(
                d.Id,
                d.BookingId,
                d.RecipientEmail,
                d.NotificationType,
                d.Subject,
                d.Status,
                d.SentAtUtc))
            .ToListAsync(cancellationToken);
}

public sealed class NotificationsUnitOfWork(
    NotificationsDbContext dbContext,
    IDomainEventDispatcher domainEventDispatcher)
    : ModuleUnitOfWork<NotificationsDbContext>(dbContext, domainEventDispatcher), INotificationsUnitOfWork;

public sealed class NotificationsDbContextDesignTimeFactory
    : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=bookinghub;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<NotificationsDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsqlOptions => npgsqlOptions.MigrationsHistoryTable(
                HistoryRepository.DefaultTableName,
                NotificationsDbContext.SchemaName));

        return new NotificationsDbContext(optionsBuilder.Options, new TenantContext());
    }
}
