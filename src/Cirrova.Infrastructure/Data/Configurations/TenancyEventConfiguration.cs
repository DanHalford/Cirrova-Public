using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class TenancyEventConfiguration : IEntityTypeConfiguration<TenancyEvent>
{
    public void Configure(EntityTypeBuilder<TenancyEvent> builder)
    {
        builder.ToTable("TenancyEvents");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.TenancyId)
               .IsRequired();

        builder.Property(e => e.OccurredAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(e => e.Title)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(e => e.Description)
               .HasMaxLength(2000);

        builder.Property(e => e.Category)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(e => e.TagKey)
               .HasMaxLength(200);

        builder.Property(e => e.TagValue)
               .HasMaxLength(200);

        builder.Property(e => e.CreatedAt)
               .HasColumnType("datetime2")
               .IsRequired();

        builder.Property(e => e.UpdatedAt)
               .HasColumnType("datetime2");

        builder.HasIndex(e => e.TenancyId);
        builder.HasIndex(e => new { e.TenancyId, e.OccurredAt });
        builder.HasIndex(e => e.CreatedByUserId);
    }
}
