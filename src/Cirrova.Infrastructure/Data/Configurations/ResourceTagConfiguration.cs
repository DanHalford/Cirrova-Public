using Cirrova.Core.Models.Tagging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ResourceTagConfiguration : IEntityTypeConfiguration<ResourceTag>
{
    /// <summary>Case-insensitive collation: Azure tag keys are case-insensitive regardless of the database default.</summary>
    public const string CaseInsensitiveCollation = "SQL_Latin1_General_CP1_CI_AS";

    public void Configure(EntityTypeBuilder<ResourceTag> builder)
    {
        builder.ToTable("ResourceTags");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.ArmResourceId).IsRequired().HasMaxLength(1000);

        // Azure allows tag keys of up to 512 characters and values of up to 256. (Key, Value) is
        // indexed, and 512 + 256 characters keeps the index key inside SQL Server's 1700-byte limit.
        builder.Property(t => t.Key).IsRequired().HasMaxLength(512).UseCollation(CaseInsensitiveCollation);
        builder.Property(t => t.Value).IsRequired().HasMaxLength(256).UseCollation(CaseInsensitiveCollation);

        builder.HasIndex(t => t.ArmResourceId);
        builder.HasIndex(t => new { t.Key, t.Value });
    }
}
