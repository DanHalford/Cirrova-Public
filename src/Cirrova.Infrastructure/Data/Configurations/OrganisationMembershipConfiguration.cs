using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class OrganisationMembershipConfiguration : IEntityTypeConfiguration<OrganisationMembership>
{
    public void Configure(EntityTypeBuilder<OrganisationMembership> builder)
    {
        builder.ToTable("OrganisationMemberships");

        builder.HasKey(m => new { m.UserId, m.OrganisationId });

        builder.Property(m => m.IsOwner)
               .IsRequired();

        builder.Property(m => m.JoinedAt)
               .HasColumnType("datetime2");

        builder.HasOne(m => m.User)
               .WithMany(u => u.OrganisationMemberships)
               .HasForeignKey(m => m.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Organisation)
               .WithMany(o => o.Members)
               .HasForeignKey(m => m.OrganisationId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => m.OrganisationId);
    }
}
