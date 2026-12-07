using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class UserPasskeyConfiguration : IEntityTypeConfiguration<UserPasskey>
{
    public void Configure(EntityTypeBuilder<UserPasskey> builder)
    {
        builder.ToTable("UserPasskeys");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
               .ValueGeneratedOnAdd();

        // WebAuthn caps credential IDs at 1023 bytes; SQL Server's unique index key limit
        // is 1700 bytes, so the full ID can be indexed directly.
        builder.Property(p => p.CredentialId)
               .IsRequired()
               .HasMaxLength(1023);

        builder.HasIndex(p => p.CredentialId)
               .IsUnique();

        builder.Property(p => p.PublicKey)
               .IsRequired();

        builder.Property(p => p.Transports)
               .HasMaxLength(200);

        builder.Property(p => p.AttestationFormat)
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(p => p.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(p => p.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(p => p.LastUsedAt)
               .HasColumnType("datetime2");

        builder.HasOne(p => p.User)
               .WithMany(u => u.Passkeys)
               .HasForeignKey(p => p.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.UserId);
    }
}
