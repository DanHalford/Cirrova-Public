using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
               .ValueGeneratedOnAdd();

        builder.Property(u => u.Email)
               .IsRequired()
               .HasMaxLength(256);

        builder.HasIndex(u => u.Email)
               .IsUnique();

        builder.Property(u => u.DisplayName)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(u => u.PasswordHash)
               .HasMaxLength(100);

        builder.Property(u => u.ExternalIssuer)
               .HasMaxLength(500);

        builder.Property(u => u.ExternalSubject)
               .HasMaxLength(255);

        builder.HasIndex(u => new { u.ExternalIssuer, u.ExternalSubject })
               .IsUnique()
               .HasFilter("[ExternalSubject] IS NOT NULL");

        builder.Property(u => u.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(u => u.LastLoginAt)
               .HasColumnType("datetime2");

        builder.Property(u => u.MustChangePassword)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(u => u.IsDisabled)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(u => u.TotpSecretEncrypted)
               .HasMaxLength(500);

        builder.Property(u => u.TotpEnabled)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(u => u.PasswordResetTokenHash)
               .HasMaxLength(64);

        builder.Property(u => u.PasswordResetTokenExpiresAt)
               .HasColumnType("datetime2");

        builder.Property(u => u.TimeZoneId)
               .HasMaxLength(100);

        builder.Property(u => u.WeeklyDigestEnabled)
               .IsRequired()
               .HasDefaultValue(true);

        builder.Property(u => u.WeeklyDigestLastSentAt)
               .HasColumnType("datetime2");
    }
}
