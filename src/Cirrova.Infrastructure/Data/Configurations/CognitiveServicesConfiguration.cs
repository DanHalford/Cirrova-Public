using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class CognitiveServicesConfiguration : IEntityTypeConfiguration<CognitiveServicesResource>
{
    public void Configure(EntityTypeBuilder<CognitiveServicesResource> builder)
    {
        builder.ToTable("CognitiveServicesAccounts");

        builder.Property(c => c.Kind).HasMaxLength(100);
        builder.Property(c => c.SkuName).HasMaxLength(100);
        builder.Property(c => c.Endpoint).HasMaxLength(500);
        builder.Property(c => c.PublicNetworkAccess).HasMaxLength(50);
        builder.Property(c => c.CustomSubDomainName).HasMaxLength(200);

        builder.Property(c => c.TotalCallsTotal).HasColumnType("float");
        builder.Property(c => c.SuccessfulCallsTotal).HasColumnType("float");
        builder.Property(c => c.TotalErrorsTotal).HasColumnType("float");
        builder.Property(c => c.BlockedCallsTotal).HasColumnType("float");
        builder.Property(c => c.TotalTokenCallsTotal).HasColumnType("float");
        builder.Property(c => c.LatencyAvg).HasColumnType("float");
        builder.Property(c => c.LatencyP95).HasColumnType("float");
        builder.Property(c => c.MetricsCollectedAt).HasColumnType("datetime2");

        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(c => c.MetricDataPoints);
    }
}
