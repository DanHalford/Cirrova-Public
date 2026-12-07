using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class AksClusterConfiguration : IEntityTypeConfiguration<AksClusterResource>
{
    public void Configure(EntityTypeBuilder<AksClusterResource> builder)
    {
        builder.ToTable("AksClusters");

        builder.Property(a => a.KubernetesVersion).HasMaxLength(50);
        builder.Property(a => a.ProvisioningState).HasMaxLength(50);
        builder.Property(a => a.SystemNodePoolVmSize).HasMaxLength(100);
        builder.Property(a => a.NetworkPlugin).HasMaxLength(50);


        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(a => a.MetricDataPoints);
    }
}
