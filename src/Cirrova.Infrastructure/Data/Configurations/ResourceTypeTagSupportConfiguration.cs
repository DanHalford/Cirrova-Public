using Cirrova.Core.Models.Tagging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ResourceTypeTagSupportConfiguration : IEntityTypeConfiguration<ResourceTypeTagSupport>
{
    public void Configure(EntityTypeBuilder<ResourceTypeTagSupport> builder)
    {
        builder.ToTable("ResourceTypeTagSupport");
        builder.HasKey(t => t.ArmResourceType);

        // Stored lower-case and compared with LOWER() against resource rows, so no explicit
        // collation: that avoids a collation conflict with ArmResourceType on the resource tables.
        builder.Property(t => t.ArmResourceType).HasMaxLength(200);
        builder.Property(t => t.Source).IsRequired().HasMaxLength(20);
        builder.Property(t => t.Notes).HasMaxLength(500);
        builder.Property(t => t.UpdatedAt).HasColumnType("datetime2");
    }
}
