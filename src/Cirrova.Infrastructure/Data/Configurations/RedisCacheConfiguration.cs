using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class RedisCacheConfiguration : IEntityTypeConfiguration<RedisCacheResource>
{
    public void Configure(EntityTypeBuilder<RedisCacheResource> builder)
    {
        builder.ToTable("RedisCaches");

        builder.Property(r => r.Sku).HasMaxLength(100);
        builder.Property(r => r.Size).HasMaxLength(50);

        builder.Property(r => r.CpuPercentAvg).HasColumnType("float");
        builder.Property(r => r.CpuPercentP95).HasColumnType("float");
        builder.Property(r => r.CpuPercentMax).HasColumnType("float");
        builder.Property(r => r.UsedMemoryPercentAvg).HasColumnType("float");
        builder.Property(r => r.UsedMemoryPercentP95).HasColumnType("float");
        builder.Property(r => r.UsedMemoryPercentMax).HasColumnType("float");
        builder.Property(r => r.OperationsPerSecAvg).HasColumnType("float");
        builder.Property(r => r.OperationsPerSecP95).HasColumnType("float");
        builder.Property(r => r.MetricsCollectedAt).HasColumnType("datetime2");

        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(r => r.MetricDataPoints);
    }
}
