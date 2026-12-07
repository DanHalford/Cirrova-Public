using Cirrova.Core.Models.Identity;
using Cirrova.Core.Models.Tagging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class RequiredTagConfiguration : IEntityTypeConfiguration<RequiredTag>
{
    public void Configure(EntityTypeBuilder<RequiredTag> builder)
    {
        builder.ToTable("RequiredTags");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Key).IsRequired().HasMaxLength(512)
               .HasColumnType(ResourceTagConfiguration.CaseInsensitiveText);
        builder.Property(t => t.Description).HasMaxLength(500);

        // One row per key per organisation (case-insensitive via the citext column).
        builder.HasIndex(t => new { t.OrganisationId, t.Key }).IsUnique();

        builder.HasOne<Organisation>()
               .WithMany()
               .HasForeignKey(t => t.OrganisationId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
