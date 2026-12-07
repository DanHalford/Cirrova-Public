using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class ReportRunConfiguration : IEntityTypeConfiguration<ReportRun>
{
    public void Configure(EntityTypeBuilder<ReportRun> builder)
    {
        builder.ToTable("ReportRuns");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Status)
               .HasConversion<string>()
               .IsRequired()
               .HasMaxLength(20);

        builder.Property(r => r.QueuedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.StartedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.CompletedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.ErrorMessage)
               .HasMaxLength(2000);

        builder.Property(r => r.BlobPath)
               .HasMaxLength(500);

        // Support listing runs for a report ordered by time
        builder.HasIndex(r => new { r.ReportId, r.QueuedAt })
               .IsDescending(false, true);

        // Report FK is set up on the HasMany side in ReportConfiguration
        // TriggeredBy: nullable FK, set to null on user deletion to preserve run history
        builder.HasOne(r => r.TriggeredBy)
               .WithMany()
               .HasForeignKey(r => r.TriggeredByUserId)
               .IsRequired(false)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
