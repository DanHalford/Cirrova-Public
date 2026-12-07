using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for <see cref="AzureSubscription"/>.
/// </summary>
public class AzureSubscriptionConfiguration : IEntityTypeConfiguration<AzureSubscription>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AzureSubscription> builder)
    {
        builder.ToTable("AzureSubscriptions");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id)
               .ValueGeneratedOnAdd();

        builder.Property(s => s.TenancyId)
               .IsRequired();

        builder.Property(s => s.SubscriptionId)
               .IsRequired()
               .HasMaxLength(36);

        builder.HasIndex(s => s.SubscriptionId);

        builder.Property(s => s.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(s => s.IsEnabled)
               .IsRequired();

        builder.Property(s => s.FirstSeenAt)
               .HasColumnType("datetime2");

        builder.Property(s => s.LastSeenAt)
               .HasColumnType("datetime2");
    }
}
