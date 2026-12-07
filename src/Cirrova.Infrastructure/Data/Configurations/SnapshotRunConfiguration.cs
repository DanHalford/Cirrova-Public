using Cirrova.Core.Enums;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="SnapshotRun"/>.
/// </summary>
public class SnapshotRunConfiguration : IEntityTypeConfiguration<SnapshotRun>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SnapshotRun> builder)
    {
        builder.ToTable("SnapshotRuns");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id)
               .ValueGeneratedOnAdd();

        // OrganisationId is nullable — per-org scheduled runs set this; global/manual runs leave it null
        builder.Property(r => r.OrganisationId)
               .IsRequired(false);

        builder.HasOne<Organisation>()
               .WithMany()
               .HasForeignKey(r => r.OrganisationId)
               .IsRequired(false)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.OrganisationId);

        // TenancyId is nullable — runs may be tenancy-scoped or global
        builder.Property(r => r.TenancyId)
               .IsRequired(false);

        // Store enums as strings for readability
        builder.Property(r => r.Status)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(r => r.TriggerSource)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(r => r.RunType)
               .HasConversion<string>()
               .IsRequired()
               .HasDefaultValue(RunType.Standard);

        builder.Property(r => r.StartedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.CompletedAt)
               .HasColumnType("datetime2");

        builder.Property(r => r.ErrorMessage)
               .HasMaxLength(4000);

        // Composite index to support recent-runs-by-tenancy queries
        builder.HasIndex(r => new { r.TenancyId, r.StartedAt })
               .IsDescending(false, true);

        // Tenancy deletion must not cascade — runs are audit history
        builder.HasOne(r => r.Tenancy)
               .WithMany(t => t.SnapshotRuns)
               .HasForeignKey(r => r.TenancyId)
               .IsRequired(false)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Subscriptions)
               .WithOne(s => s.SnapshotRun)
               .HasForeignKey(s => s.SnapshotRunId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
