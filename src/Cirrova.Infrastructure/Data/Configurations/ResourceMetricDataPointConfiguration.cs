using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// Hourly Azure Monitor readings. The primary key ends with the time column so the table can
/// become a TimescaleDB hypertable partitioned on <c>PeriodStart</c> (see
/// <see cref="TimeSeries.TimescaleInitializer"/>), and it serves the per-resource,
/// per-metric range queries directly.
/// </summary>
public class ResourceMetricDataPointConfiguration : IEntityTypeConfiguration<ResourceMetricDataPoint>
{
    public const string TableName = "ResourceMetricDataPoints";

    public void Configure(EntityTypeBuilder<ResourceMetricDataPoint> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(p => new { p.ResourceArmId, p.MetricName, p.PeriodStart });

        builder.Property(p => p.ResourceArmId).IsRequired().HasMaxLength(1000);
        builder.Property(p => p.MetricName).IsRequired().HasMaxLength(100);

        builder.HasIndex(p => p.PeriodStart);
    }
}
