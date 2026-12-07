using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class OrganisationSsoConfigConfiguration : IEntityTypeConfiguration<OrganisationSsoConfig>
{
    public void Configure(EntityTypeBuilder<OrganisationSsoConfig> builder)
    {
        builder.HasKey(c => c.OrganisationId);
        builder.ToTable("OrganisationSsoConfigs");

        builder.Property(c => c.EntraTenantId).IsRequired().HasMaxLength(100);
        builder.Property(c => c.UpdatedAt).IsRequired().HasColumnType("datetime2");

        // Index to support the finalize endpoint's tenant-ID lookup.
        builder.HasIndex(c => c.EntraTenantId);

        builder.HasOne(c => c.Organisation)
            .WithOne()
            .HasForeignKey<OrganisationSsoConfig>(c => c.OrganisationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
