using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class PlatformSettingsConfiguration : IEntityTypeConfiguration<PlatformSettings>
{
    public void Configure(EntityTypeBuilder<PlatformSettings> builder)
    {
        builder.ToTable("PlatformSettings");

        builder.HasKey(p => p.Id);

        // Id is always 1 — never DB-generated
        builder.Property(p => p.Id)
               .ValueGeneratedNever();

        builder.Property(p => p.EmailSenderAddress)
               .HasMaxLength(320);

        builder.Property(p => p.EmailSenderDisplayName)
               .HasMaxLength(200);
    }
}
