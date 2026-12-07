using Cirrova.Core.Models.Tagging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ResourceTagConfiguration : IEntityTypeConfiguration<ResourceTag>
{
    /// <summary>
    /// PostgreSQL case-insensitive text type. Azure tag keys are case-insensitive, so tag keys
    /// and values compare, group and index case-insensitively (requires the citext extension,
    /// enabled in <see cref="CirrovaDbContext.OnModelCreating"/>).
    /// </summary>
    public const string CaseInsensitiveText = "citext";

    public void Configure(EntityTypeBuilder<ResourceTag> builder)
    {
        builder.ToTable("ResourceTags");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.ArmResourceId).IsRequired().HasMaxLength(1000);

        // Azure allows tag keys of up to 512 characters and values of up to 256; the collector
        // enforces those lengths (citext columns carry no length limit of their own).
        builder.Property(t => t.Key).IsRequired().HasMaxLength(512).HasColumnType(CaseInsensitiveText);
        builder.Property(t => t.Value).IsRequired().HasMaxLength(256).HasColumnType(CaseInsensitiveText);

        builder.HasIndex(t => t.ArmResourceId);
        builder.HasIndex(t => new { t.Key, t.Value });
    }
}
