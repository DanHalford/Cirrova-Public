using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class TenancyWebhookConfiguration : IEntityTypeConfiguration<TenancyWebhook>
{
    public void Configure(EntityTypeBuilder<TenancyWebhook> builder)
    {
        builder.ToTable("TenancyWebhooks");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedOnAdd();

        builder.Property(w => w.TenancyId).IsRequired();
        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Url).IsRequired().HasMaxLength(2048);
        builder.Property(w => w.SigningKey).IsRequired().HasMaxLength(128);
        builder.Property(w => w.EventTypesJson).HasMaxLength(500);
        builder.Property(w => w.CustomHeadersJson).HasMaxLength(4000);
        builder.Property(w => w.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(w => w.UpdatedAt).HasColumnType("datetime2");

        builder.HasMany(w => w.Deliveries)
               .WithOne(d => d.Webhook)
               .HasForeignKey(d => d.WebhookId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(w => w.TenancyId);
    }
}
