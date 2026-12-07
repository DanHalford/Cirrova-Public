using Cirrova.Core.Models.Alerting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class AlertRuleDeliveryConfiguration : IEntityTypeConfiguration<AlertRuleDelivery>
{
    public void Configure(EntityTypeBuilder<AlertRuleDelivery> builder)
    {
        builder.ToTable("AlertRuleDeliveries");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedOnAdd();

        builder.Property(d => d.AlertRuleId).IsRequired();
        builder.Property(d => d.AlertChannelId).IsRequired();

        builder.Property(d => d.EventType)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(d => d.EntityId)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(d => d.EntityStateKey)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(d => d.Status)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(d => d.AttemptedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(d => d.ErrorMessage)
               .HasMaxLength(2000);

        builder.HasIndex(d => d.AlertRuleId);
        // Matches the deduplication lookup in AlertRuleRepository.DeliveryExistsAsync, which
        // is keyed on channel and event instance rather than on the rule.
        builder.HasIndex(d => new { d.AlertChannelId, d.EntityId, d.EntityStateKey });
    }
}
