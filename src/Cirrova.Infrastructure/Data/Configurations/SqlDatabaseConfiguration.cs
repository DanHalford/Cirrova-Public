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

        builder.Property(s => s.MinVCores).HasColumnType("float");

        builder.Property(s => s.DtuPercentAvg).HasColumnType("float");
        builder.Property(s => s.DtuPercentP95).HasColumnType("float");
        builder.Property(s => s.DtuPercentMax).HasColumnType("float");
        builder.Property(s => s.CpuPercentAvg).HasColumnType("float");
        builder.Property(s => s.CpuPercentP95).HasColumnType("float");
        builder.Property(s => s.CpuPercentMax).HasColumnType("float");
        builder.Property(s => s.SqlInstanceCpuPercentAvg).HasColumnType("float");
        builder.Property(s => s.SqlInstanceCpuPercentP95).HasColumnType("float");
        builder.Property(s => s.SqlInstanceCpuPercentMax).HasColumnType("float");
        builder.Property(s => s.DataIoPercentAvg).HasColumnType("float");
        builder.Property(s => s.DataIoPercentP95).HasColumnType("float");
        builder.Property(s => s.DataIoPercentMax).HasColumnType("float");
        builder.Property(s => s.StoragePercent).HasColumnType("float");
        builder.Property(s => s.MetricsCollectedAt).HasColumnType("datetime2");

        // MetricDataPoints is transient — populated during enrichment, then extracted
        // by the collection pipeline. It is never persisted on this entity.
        builder.Ignore(s => s.MetricDataPoints);
    }
}
