using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class SqlDatabaseConfiguration : IEntityTypeConfiguration<SqlDatabaseResource>
{
    public void Configure(EntityTypeBuilder<SqlDatabaseResource> builder)
    {
        builder.ToTable("SqlDatabases");

        builder.Property(s => s.ServerName).HasMaxLength(200);
        builder.Property(s => s.Edition).HasMaxLength(100);
        builder.Property(s => s.ServiceObjective).HasMaxLength(100);
        builder.Property(s => s.PurchasingModel).HasMaxLength(10);
        builder.Property(s => s.LicenseType).HasMaxLength(50);



        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(s => s.MetricDataPoints);
    }
}
