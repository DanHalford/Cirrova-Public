using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class KustoClusterConfiguration : IEntityTypeConfiguration<KustoClusterResource>
{
    public void Configure(EntityTypeBuilder<KustoClusterResource> builder)
    {
        builder.Property(k => k.Sku).HasMaxLength(100);
        builder.Property(k => k.Tier).HasMaxLength(50);
        builder.Property(k => k.State).HasMaxLength(50);

        builder.Property(k => k.CpuPercentAvg).HasColumnType("float");
        builder.Property(k => k.CpuPercentP95).HasColumnType("float");
        builder.Property(k => k.CpuPercentMax).HasColumnType("float");

        builder.Property(k => k.IngestionLatencySecAvg).HasColumnType("float");
        builder.Property(k => k.IngestionLatencySecP95).HasColumnType("float");
        builder.Property(k => k.IngestionLatencySecMax).HasColumnType("float");
        builder.Property(k => k.IngestionUtilizationAvg).HasColumnType("float");
        builder.Property(k => k.IngestionUtilizationMax).HasColumnType("float");

        builder.Property(k => k.CacheUtilizationAvg).HasColumnType("float");
        builder.Property(k => k.CacheUtilizationMax).HasColumnType("float");
        builder.Property(k => k.QueryDurationMsAvg).HasColumnType("float");
        builder.Property(k => k.QueryDurationMsP95).HasColumnType("float");
        builder.Property(k => k.QueryDurationMsMax).HasColumnType("float");
        builder.Property(k => k.ThrottledQueriesTotal).HasColumnType("float");

        builder.Property(k => k.MaterializedViewAgeMinsAvg).HasColumnType("float");
        builder.Property(k => k.MaterializedViewAgeMinsMax).HasColumnType("float");

        builder.Property(k => k.MetricsCollectedAt).HasColumnType("datetime2");
    }
}
