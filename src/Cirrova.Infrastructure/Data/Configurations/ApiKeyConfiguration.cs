using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("ApiKeys");

        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id)
               .ValueGeneratedOnAdd();

        builder.Property(k => k.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(k => k.KeyHash)
               .IsRequired()
               .HasMaxLength(100);

        builder.HasIndex(k => k.KeyHash)
               .IsUnique();

        builder.Property(k => k.KeyPrefix)
               .IsRequired()
               .HasMaxLength(20);

        builder.Property(k => k.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(k => k.ExpiresAt)
               .HasColumnType("datetime2");

        builder.Property(k => k.LastUsedAt)
               .HasColumnType("datetime2");

        builder.Property(k => k.RevokedAt)
               .HasColumnType("datetime2");

        builder.HasOne(k => k.User)
               .WithMany(u => u.ApiKeys)
               .HasForeignKey(k => k.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(k => k.UserId);
        builder.HasIndex(k => k.OrganisationId);
    }
}
