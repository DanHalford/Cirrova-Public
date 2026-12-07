using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="ResourceDailyCost"/>.
/// </summary>
public class ResourceDailyCostConfiguration : IEntityTypeConfiguration<ResourceDailyCost>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ResourceDailyCost> builder)
    {
        builder.ToTable("ResourceDailyCosts");

        // Composite natural PK: one row per resource per day.
        builder.HasKey(c => new { c.ResourceArmId, c.Date });

        builder.Property(c => c.ResourceArmId).IsRequired().HasMaxLength(1000);
        builder.Property(c => c.Date).IsRequired();
        builder.Property(c => c.Cost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.Currency).IsRequired().HasMaxLength(10);
        builder.Property(c => c.LastUpdatedByRunId).IsRequired(false);

        // No FK to SnapshotRun — cost rows outlive individual run records.
    }
}
