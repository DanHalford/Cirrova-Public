using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="AzureTenancy"/>.
/// </summary>
public class AzureTenancyConfiguration : IEntityTypeConfiguration<AzureTenancy>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AzureTenancy> builder)
    {
        builder.ToTable("AzureTenancies");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id)
               .ValueGeneratedOnAdd();

        builder.Property(t => t.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(t => t.AzureTenantId)
               .IsRequired()
               .HasMaxLength(36);

        builder.HasIndex(t => t.AzureTenantId);

        builder.Property(t => t.IsEnabled)
               .IsRequired();

        builder.Property(t => t.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(t => t.UpdatedAt)
               .HasColumnType("datetime2");

        builder.Property(t => t.CostCentreTagPrefix)
               .HasMaxLength(200);

        builder.Property(t => t.AnomalyMinDailyIncrease)
               .HasColumnType("decimal(18,4)");

        builder.Property(t => t.AnomalyMinPercentageIncrease)
               .HasColumnType("decimal(5,4)");

        builder.Property(t => t.AnomalyAlertRecipientsJson)
               .HasMaxLength(4000);

        // Cascade delete credentials when tenancy is removed
        builder.HasMany(t => t.Credentials)
               .WithOne(c => c.Tenancy)
               .HasForeignKey(c => c.TenancyId)
               .OnDelete(DeleteBehavior.Cascade);

        // Cascade delete subscriptions when tenancy is removed
        builder.HasMany(t => t.Subscriptions)
               .WithOne(s => s.Tenancy)
               .HasForeignKey(s => s.TenancyId)
               .OnDelete(DeleteBehavior.Cascade);

        // Snapshot runs are audit history — set TenancyId to null rather than cascade delete
        builder.HasMany(t => t.SnapshotRuns)
               .WithOne(r => r.Tenancy)
               .HasForeignKey(r => r.TenancyId)
               .IsRequired(false)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.OrganisationId)
               .IsRequired();

        builder.HasIndex(t => t.OrganisationId);

        builder.HasMany(t => t.Webhooks)
               .WithOne(w => w.Tenancy)
               .HasForeignKey(w => w.TenancyId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
