using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class TenancyMembershipConfiguration : IEntityTypeConfiguration<TenancyMembership>
{
    public void Configure(EntityTypeBuilder<TenancyMembership> builder)
    {
        builder.ToTable("TenancyMemberships");

        builder.HasKey(m => new { m.UserId, m.TenancyId });

        builder.Property(m => m.Role)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(m => m.GrantedAt)
               .HasColumnType("datetime2");

        builder.HasOne(m => m.User)
               .WithMany(u => u.TenancyMemberships)
               .HasForeignKey(m => m.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Tenancy)
               .WithMany(t => t.TenancyMemberships)
               .HasForeignKey(m => m.TenancyId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => m.TenancyId);
    }
}
