using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingHub.Modules.Tenants.Infrastructure.Data.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id)
            .HasConversion(id => id.Value, value => TenantId.From(value))
            .ValueGeneratedNever();

        builder.Property(t => t.Name)
            .HasMaxLength(Tenant.MaxNameLength)
            .IsRequired();

        builder.Property(t => t.Slug)
            .HasMaxLength(Tenant.MaxSlugLength)
            .IsRequired();

        builder.HasIndex(t => t.Slug).IsUnique();

        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(t => t.Plan)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(t => t.CreatedAtUtc).IsRequired();

        builder.OwnsOne(t => t.Settings, settings =>
        {
            settings.Property(s => s.Currency)
                .HasColumnName("Currency")
                .HasMaxLength(TenantSettings.MaxCurrencyLength)
                .IsRequired();

            settings.Property(s => s.MarkupPercent)
                .HasColumnName("MarkupPercent")
                .HasPrecision(5, 2)
                .IsRequired();

            settings.Property(s => s.Language)
                .HasColumnName("Language")
                .HasMaxLength(TenantSettings.MaxLanguageLength)
                .IsRequired();

            settings.Property(s => s.EnabledProviders)
                .HasColumnName("EnabledProviders")
                .HasMaxLength(TenantSettings.MaxProvidersLength)
                .IsRequired();
        });
    }
}

internal sealed class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    public void Configure(EntityTypeBuilder<TenantMembership> builder)
    {
        builder.ToTable("memberships");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id)
            .HasConversion(id => id.Value, value => TenantMembershipId.From(value))
            .ValueGeneratedNever();

        builder.Property(m => m.TenantId).IsRequired();
        builder.Property(m => m.KeycloakUserId)
            .HasMaxLength(TenantMembership.MaxKeycloakUserIdLength)
            .IsRequired();
        builder.Property(m => m.Email)
            .HasMaxLength(TenantMembership.MaxEmailLength)
            .IsRequired();
        builder.Property(m => m.Role)
            .HasMaxLength(TenantMembership.MaxRoleLength)
            .IsRequired();
        builder.Property(m => m.Status)
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(m => m.InvitedAtUtc).IsRequired();

        builder.HasIndex(m => new { m.TenantId, m.Email }).IsUnique();
    }
}
