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





    }
}
