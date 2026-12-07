using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// Maps <see cref="ResourceCostSummary"/> as a keyless EF entity backed by the
/// <c>vw_ResourceCostSummary</c> database view.
/// Keyless entities are read-only — EF will never try to INSERT/UPDATE/DELETE them.
/// </summary>
public class ResourceCostSummaryConfiguration : IEntityTypeConfiguration<ResourceCostSummary>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ResourceCostSummary> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_ResourceCostSummary");

        builder.Property(c => c.ResourceArmId).IsRequired().HasMaxLength(1000);
        builder.Property(c => c.AvgDailyCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.EstimatedMonthlyCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.Currency).IsRequired().HasMaxLength(10);
        builder.Property(c => c.Last30DayCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.DaysOfData).IsRequired();
    }
}
