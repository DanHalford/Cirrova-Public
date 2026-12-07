using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class TenancyWebhookDeliveryConfiguration : IEntityTypeConfiguration<TenancyWebhookDelivery>
{
    public void Configure(EntityTypeBuilder<TenancyWebhookDelivery> builder)
    {
        builder.ToTable("TenancyWebhookDeliveries");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedOnAdd();

        builder.Property(d => d.WebhookId).IsRequired();
        builder.Property(d => d.TenancyId).IsRequired();
        builder.Property(d => d.EventType).IsRequired().HasMaxLength(100);
        builder.Property(d => d.Payload).IsRequired().HasColumnType("nvarchar(max)");
        builder.Property(d => d.AttemptedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(d => d.NextRetryAt).HasColumnType("datetime2");
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(d => d.ResponseBody).HasMaxLength(1000);
        builder.Property(d => d.ErrorMessage).HasMaxLength(2000);

        builder.HasIndex(d => new { d.Status, d.NextRetryAt });
        builder.HasIndex(d => d.WebhookId);
        builder.HasIndex(d => d.TenancyId);
    }
}
