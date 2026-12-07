using Cirrova.Core.Enums;
using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class CostAnomalyConfiguration : IEntityTypeConfiguration<CostAnomaly>
{
    public void Configure(EntityTypeBuilder<CostAnomaly> builder)
    {
        builder.ToTable("CostAnomalies");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        builder.Property(a => a.ResourceArmId)
               .IsRequired()
               .HasMaxLength(1000);

        builder.Property(a => a.ResourceName)
               .IsRequired()
               .HasMaxLength(260);

        builder.Property(a => a.ResourceType)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(a => a.ResourceGroup)
               .IsRequired()
               .HasMaxLength(260);

        builder.Property(a => a.SubscriptionId)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(a => a.SubscriptionName)
               .HasMaxLength(260);

        builder.Property(a => a.Severity)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(a => a.Status)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(a => a.BaselineDailyAverage)
               .HasColumnType("decimal(18,4)");

        builder.Property(a => a.AnomalyDailyAverage)
               .HasColumnType("decimal(18,4)");

        builder.Property(a => a.Currency)
               .IsRequired()
               .HasMaxLength(10);

        builder.Property(a => a.Detail)
               .IsRequired()
               .HasMaxLength(2000);

        builder.Property(a => a.DetectedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(a => a.AcknowledgedAt)
               .HasColumnType("datetime2");

        builder.Property(a => a.ResolvedAt)
               .HasColumnType("datetime2");

        // Common access patterns
        builder.HasIndex(a => a.SubscriptionId);
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => new { a.ResourceArmId, a.Status });
    }
}
