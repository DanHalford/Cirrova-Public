using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCostSummaryViewExcludeDeleted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add a helper view that unions the ARM IDs of all active (non-deleted)
            // resources across every TPC concrete table.  This is used by
            // vw_ResourceCostSummary so that deleted resources are excluded from
            // projected cost calculations while their historical daily-cost rows
            // are preserved in ResourceDailyCosts.
            migrationBuilder.Sql("""
                CREATE VIEW vw_ActiveResourceIds AS
                    SELECT ArmResourceId FROM VirtualMachines          WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM VirtualMachineScaleSets  WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM ManagedDisks             WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM DiskSnapshots            WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM StorageAccounts          WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM LogAnalyticsWorkspaces   WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM RecoveryServicesVaults   WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM BackupVaults             WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM AppServicePlans          WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM AppServices              WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM LogicApps                WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM FrontDoors               WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM PublicIpAddresses        WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM PrivateEndpoints         WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM SqlDatabases             WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM RedisCaches              WHERE DeletedAt IS NULL
                    UNION ALL SELECT ArmResourceId FROM Resources                WHERE DeletedAt IS NULL;
                """);

            // Recreate vw_ResourceCostSummary so it only projects costs for active
            // resources.  The INNER JOIN to vw_ActiveResourceIds means:
            //   - Deleted resources (DeletedAt IS NOT NULL) are excluded.
            //   - Resources not yet tracked by Cirrova (no row in any concrete table)
            //     are also excluded — their cost rows are purely historical.
            migrationBuilder.Sql("DROP VIEW vw_ResourceCostSummary;");
            migrationBuilder.Sql("""
                CREATE VIEW vw_ResourceCostSummary AS
                SELECT
                    rdc.ResourceArmId,
                    AVG(rdc.Cost)                                       AS AvgDailyCost,
                    AVG(rdc.Cost) * CAST(365.25 / 12 AS decimal(18,6)) AS EstimatedMonthlyCost,
                    MAX(rdc.Currency)                                   AS Currency,
                    COUNT(*)                                            AS DaysOfData
                FROM ResourceDailyCosts rdc
                INNER JOIN vw_ActiveResourceIds a ON a.ArmResourceId = rdc.ResourceArmId
                GROUP BY rdc.ResourceArmId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_ResourceCostSummary;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_ActiveResourceIds;");

            // Restore the original view without the deleted-resource filter.
            migrationBuilder.Sql("""
                CREATE VIEW vw_ResourceCostSummary AS
                SELECT
                    ResourceArmId,
                    AVG(Cost)                                          AS AvgDailyCost,
                    AVG(Cost) * CAST(365.25 / 12 AS decimal(18,6))    AS EstimatedMonthlyCost,
                    MAX(Currency)                                      AS Currency,
                    COUNT(*)                                           AS DaysOfData
                FROM ResourceDailyCosts
                GROUP BY ResourceArmId;
                """);
        }
    }
}
