using Cirrova.Core.Enums;
using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="TenancyCredential"/>.
/// </summary>
public class TenancyCredentialConfiguration : IEntityTypeConfiguration<TenancyCredential>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TenancyCredential> builder)
    {
        builder.ToTable("TenancyCredentials");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
               .ValueGeneratedOnAdd();

        builder.Property(c => c.TenancyId)
               .IsRequired();

        // Store the enum as its string name for readability in the database
        builder.Property(c => c.CredentialType)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(c => c.ClientId)
               .HasMaxLength(200);

        builder.Property(c => c.EncryptedSecret)
               .HasMaxLength(4000);

        builder.Property(c => c.CertificateThumbprint)
               .HasMaxLength(200);

        builder.Property(c => c.IsActive)
               .IsRequired();

        builder.Property(c => c.CreatedAt)
               .HasColumnType("datetime2");
    }
}
