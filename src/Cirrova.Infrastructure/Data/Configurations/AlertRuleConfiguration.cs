using Cirrova.Core.Models.Alerting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class AlertRuleConfiguration : IEntityTypeConfiguration<AlertRule>
{
    public void Configure(EntityTypeBuilder<AlertRule> builder)
    {
        builder.ToTable("AlertRules");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedOnAdd();

        builder.Property(r => r.OrganisationId).IsRequired();

        builder.Property(r => r.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(r => r.EventType)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(r => r.IsEnabled).IsRequired();

        builder.Property(r => r.ScopeJson);

        builder.Property(r => r.ChannelIdsJson)
               .HasMaxLength(4000);

        builder.Property(r => r.CreatedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(r => r.UpdatedAt)
               .HasColumnType("datetime2");

        builder.HasIndex(r => r.OrganisationId);
        builder.HasIndex(r => new { r.OrganisationId, r.EventType });
    }
}
