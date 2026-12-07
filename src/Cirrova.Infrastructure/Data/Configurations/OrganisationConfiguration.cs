using Cirrova.Core.Enums;
using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class OrganisationConfiguration : IEntityTypeConfiguration<Organisation>
{
    public void Configure(EntityTypeBuilder<Organisation> builder)
    {
        builder.ToTable("Organisations");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
               .ValueGeneratedOnAdd();

        builder.Property(o => o.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(o => o.Slug)
               .IsRequired()
               .HasMaxLength(200);

        builder.HasIndex(o => o.Slug)
               .IsUnique();

        builder.Property(o => o.IsEnabled)
               .IsRequired();

        builder.Property(o => o.DefaultCurrency)
               .IsRequired()
               .HasMaxLength(3)
               .HasDefaultValue("USD");

        builder.Property(o => o.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(o => o.EnforceMfa)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(o => o.LogoData)
               .HasColumnType("varbinary(max)");

        builder.Property(o => o.LogoMediaType)
               .HasMaxLength(100);

        // SaaS licensing columns
        builder.Property(o => o.SaasLicenceLevel)
               .IsRequired()
               .HasDefaultValue(SaasLicenceLevel.None);
        builder.Property(o => o.SaasIsTrial)
               .IsRequired()
               .HasDefaultValue(false);
        builder.Property(o => o.SaasTrialStartedAt)
               .HasColumnType("datetime2");
        // Override fields — null defers to plan defaults derived from SaasLicenceLevel
        builder.Property(o => o.SaasMaxResources);
        builder.Property(o => o.SaasMaxTenancies);
        builder.Property(o => o.SaasIsMultiOrg)
               .IsRequired()
               .HasDefaultValue(false);
        builder.Property(o => o.SaasIsWhiteLabel)
               .IsRequired()
               .HasDefaultValue(false);
        builder.Property(o => o.SaasLicenceExpiresAt)
               .HasColumnType("datetime2");

        // Restrict delete — don't cascade wipe all tenancies if an org is removed
        builder.HasMany(o => o.Tenancies)
               .WithOne(t => t.Organisation)
               .HasForeignKey(t => t.OrganisationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
