using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="SnapshotRunSubscription"/>.
/// </summary>
public class SnapshotRunSubscriptionConfiguration : IEntityTypeConfiguration<SnapshotRunSubscription>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SnapshotRunSubscription> builder)
    {
        builder.ToTable("SnapshotRunSubscriptions");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id)
               .ValueGeneratedOnAdd();

        builder.Property(s => s.SnapshotRunId)
               .IsRequired();

        builder.Property(s => s.SubscriptionId)
               .IsRequired()
               .HasMaxLength(36);

        builder.Property(s => s.SubscriptionName)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(s => s.CompletedAt)
               .HasColumnType("datetime2");

        builder.Property(s => s.ErrorMessage)
               .HasMaxLength(4000);
    }
}
