using Cirrova.Core.Models.Alerting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class AlertChannelConfiguration : IEntityTypeConfiguration<AlertChannel>
{
    public void Configure(EntityTypeBuilder<AlertChannel> builder)
    {
        builder.ToTable("AlertChannels");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedOnAdd();

        builder.Property(c => c.OrganisationId).IsRequired();

        builder.Property(c => c.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(c => c.Type)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(c => c.IsEnabled).IsRequired();

        builder.Property(c => c.ConfigJson);

        builder.Property(c => c.CreatedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(c => c.UpdatedAt)
               .HasColumnType("datetime2");

        builder.HasIndex(c => c.OrganisationId);
    }
}
