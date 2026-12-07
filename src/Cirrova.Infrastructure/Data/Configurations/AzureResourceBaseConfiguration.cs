using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// EF Core entity type configuration for the <see cref="AzureResourceBase"/> hierarchy.
/// Uses Table-per-Concrete-Type (TPC) — each concrete subtype gets its own fully-denormalised
/// table; the abstract base never maps to a table of its own.
/// Concrete type table names and extra column constraints are applied in
/// <see cref="CirrovaDbContext.OnModelCreating"/>.
/// </summary>
public class AzureResourceBaseConfiguration : IEntityTypeConfiguration<AzureResourceBase>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AzureResourceBase> builder)
    {
        builder.UseTpcMappingStrategy();

        // ArmResourceId is the natural primary key — each ARM resource has a globally unique ID.
        builder.HasKey(r => r.ArmResourceId);
        builder.Property(r => r.ArmResourceId).IsRequired().HasMaxLength(1000);

        // Id is a stable surrogate GUID for URL-friendly lookups.
        // Generated on first insert and never overwritten by subsequent upserts.
        builder.Property(r => r.Id)
               .IsRequired()
               .ValueGeneratedOnAdd()
               .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        builder.HasIndex(r => r.Id).IsUnique();

        builder.Property(r => r.SubscriptionId).IsRequired().HasMaxLength(36);
        builder.Property(r => r.SubscriptionName).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ResourceGroup).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ResourceGroupId).IsRequired().HasMaxLength(500);
        builder.Property(r => r.Name).IsRequired().HasMaxLength(500);
        builder.Property(r => r.ArmResourceType).IsRequired().HasMaxLength(200);
        builder.HasIndex(r => r.ArmResourceType);
        builder.Property(r => r.ResourceTypeFriendly).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Location).IsRequired().HasMaxLength(100);
        // Tags live in the ResourceTags table; CollectedTags only carries them from collection to the upsert.
        builder.Ignore(r => r.CollectedTags);
        builder.Property(r => r.Properties).HasColumnType("nvarchar(max)");

        // FirstSeenAt is set on first insert and never overwritten by subsequent upserts.
        // The SQL default ensures that any INSERT that omits the column (e.g. a code path that
        // did not explicitly set FirstSeenAt) still records a meaningful timestamp rather than
        // leaving the column at the CLR default of DateTime.MinValue.
        builder.Property(r => r.FirstSeenAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()")
               .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        builder.Property(r => r.DeletedAt).HasColumnType("datetime2");

        builder.Property(r => r.ExpiresAt).HasColumnType("datetime2");
        builder.Property(r => r.ExpiryTagInvalid).IsRequired().HasDefaultValue(false);

        // Exclude deleted resources from all standard queries so dashboards and
        // reports only show active resources. Queries that need to see deleted
        // resources (e.g. upsert de-duplication) must call IgnoreQueryFilters().
        builder.HasQueryFilter(r => r.DeletedAt == null);
    }
}
