using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("Reports");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(r => r.Description)
               .HasMaxLength(1000);

        builder.Property(r => r.ReportType)
               .HasConversion<string>()
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(r => r.DefinitionJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(r => r.ScheduleJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(r => r.CreatedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.UpdatedAt)
               .HasColumnType("datetime2");

        builder.HasIndex(r => r.OrganisationId);

        builder.HasOne(r => r.Organisation)
               .WithMany()
               .HasForeignKey(r => r.OrganisationId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.CreatedBy)
               .WithMany()
               .HasForeignKey(r => r.CreatedByUserId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Runs)
               .WithOne(rr => rr.Report)
               .HasForeignKey(rr => rr.ReportId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
