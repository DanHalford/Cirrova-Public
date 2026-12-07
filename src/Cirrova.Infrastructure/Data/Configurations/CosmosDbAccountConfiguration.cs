using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class CosmosDbAccountConfiguration : IEntityTypeConfiguration<CosmosDbAccountResource>
{
    public void Configure(EntityTypeBuilder<CosmosDbAccountResource> builder)
    {
        builder.ToTable("CosmosDbAccounts");

        builder.Property(c => c.ApiKind).HasMaxLength(50);
        builder.Property(c => c.ConsistencyLevel).HasMaxLength(50);

        builder.Property(c => c.TotalRequestUnitsTotal).HasColumnType("float");
        builder.Property(c => c.NormalizedRuConsumptionAvg).HasColumnType("float");
        builder.Property(c => c.NormalizedRuConsumptionMax).HasColumnType("float");
        builder.Property(c => c.DataUsageGbAvg).HasColumnType("float");
        builder.Property(c => c.MetricsCollectedAt).HasColumnType("datetime2");

        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(c => c.MetricDataPoints);
    }
}
