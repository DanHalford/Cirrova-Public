using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// Maps <see cref="ResourceCostSummary"/> as a keyless, read-only EF entity defined by a SQL
/// query rather than a database view, so it needs no migration and always matches the model.
/// </summary>
/// <remarks>
/// The query is attached in <see cref="CirrovaDbContext.OnModelCreating"/> by
/// <see cref="ApplySqlQuery"/>, once every concrete resource table is known.
/// </remarks>
public class ResourceCostSummaryConfiguration : IEntityTypeConfiguration<ResourceCostSummary>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ResourceCostSummary> builder)
    {
        builder.HasNoKey();

        // No table: without this, EF keeps a default table mapping alongside the SQL query and
        // migrations would create an empty "ResourceCostSummaries" table.
        builder.ToTable((string?)null);

        builder.Property(c => c.ResourceArmId).IsRequired().HasMaxLength(1000);
        builder.Property(c => c.AvgDailyCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.EstimatedMonthlyCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.Currency).IsRequired().HasMaxLength(10);
        builder.Property(c => c.Last30DayCost).HasColumnType("decimal(18,6)");
        builder.Property(c => c.DaysOfData).IsRequired();
    }

    /// <summary>
    /// Defines the summary over <c>ResourceDailyCosts</c> for resources that are still active
    /// (present, and not soft-deleted, in one of the concrete TPC resource tables):
    /// <list type="bullet">
    /// <item>AvgDailyCost spreads total cost over every day since the first cost row, up to
    /// today (UTC), so days with no billing count as zero.</item>
    /// <item>EstimatedMonthlyCost is that daily average × 365.25 / 12.</item>
    /// <item>Last30DayCost sums the 30 days ending today (UTC).</item>
    /// </list>
    /// Deleted resources and cost rows for resources Cirrova does not track are excluded.
    /// </summary>
    public static void ApplySqlQuery(ModelBuilder modelBuilder)
    {
        var resourceTables = modelBuilder.Model.GetEntityTypes()
            .Where(e => !e.ClrType.IsAbstract && typeof(AzureResourceBase).IsAssignableFrom(e.ClrType))
            .Select(e => e.GetTableName())
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct()
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        if (resourceTables.Count == 0)
            throw new InvalidOperationException("No concrete resource tables found for the cost summary query.");

        var activeIds = string.Join("\n    UNION ALL ", resourceTables.Select(t =>
            $"SELECT \"ArmResourceId\" FROM \"{t}\" WHERE \"DeletedAt\" IS NULL"));

        var sql = $"""
            SELECT
                rdc."ResourceArmId",
                SUM(rdc."Cost") / (((now() AT TIME ZONE 'UTC')::date - MIN(rdc."Date")::date) + 1)
                    AS "AvgDailyCost",
                SUM(rdc."Cost") / (((now() AT TIME ZONE 'UTC')::date - MIN(rdc."Date")::date) + 1)
                    * CAST(365.25 / 12 AS numeric(18,6))
                    AS "EstimatedMonthlyCost",
                COALESCE(SUM(CASE WHEN rdc."Date"::date >= (now() AT TIME ZONE 'UTC')::date - 29
                                  THEN rdc."Cost" ELSE 0 END), 0)
                    AS "Last30DayCost",
                MAX(rdc."Currency") AS "Currency",
                COUNT(*)::int       AS "DaysOfData"
            FROM "ResourceDailyCosts" rdc
            WHERE rdc."ResourceArmId" IN (
                {activeIds}
            )
            GROUP BY rdc."ResourceArmId"
            """;

        modelBuilder.Entity<ResourceCostSummary>().ToSqlQuery(sql);
    }
}
