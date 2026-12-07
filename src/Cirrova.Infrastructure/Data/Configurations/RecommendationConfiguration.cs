using Cirrova.Core.Enums;
using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class RecommendationConfiguration : IEntityTypeConfiguration<Recommendation>
{
    public void Configure(EntityTypeBuilder<Recommendation> builder)
    {
        builder.ToTable("Recommendations");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedOnAdd();

        builder.Property(r => r.ResourceArmId)
               .IsRequired()
               .HasMaxLength(1000);

        builder.Property(r => r.ResourceName)
               .IsRequired()
               .HasMaxLength(260);

        builder.Property(r => r.ResourceType)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(r => r.ResourceGroup)
               .IsRequired()
               .HasMaxLength(260);

        builder.Property(r => r.SubscriptionId)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(r => r.SubscriptionName)
               .HasMaxLength(260);

        builder.Property(r => r.Category)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(r => r.Severity)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(r => r.EstimatedMonthlySaving)
               .HasColumnType("decimal(18,4)");

        builder.Property(r => r.Currency)
               .HasMaxLength(10);

        builder.Property(r => r.Detail)
               .IsRequired()
               .HasMaxLength(2000);

        builder.Property(r => r.DetectedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(r => r.DismissedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.ActionTaken)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(r => r.SnoozedUntil)
               .HasColumnType("datetime2");

        // Common access patterns
        builder.HasIndex(r => r.SubscriptionId);
        builder.HasIndex(r => r.Category);
        builder.HasIndex(r => new { r.ResourceArmId, r.Category }).IsUnique();
        builder.HasIndex(r => r.DismissedAt);
    }
}
