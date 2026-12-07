using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Fxing30dayestimatedcosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW vw_ResourceCostSummary;");
            migrationBuilder.Sql("""
        CREATE VIEW vw_ResourceCostSummary AS
        SELECT
            rdc.ResourceArmId,
            SUM(rdc.Cost) / (DATEDIFF(day, MIN(rdc.Date), CAST(GETDATE() AS date)) + 1)
                AS AvgDailyCost,
            SUM(rdc.Cost) / (DATEDIFF(day, MIN(rdc.Date), CAST(GETDATE() AS date)) + 1)
                * CAST(365.25 / 12 AS decimal(18,6))
                AS EstimatedMonthlyCost,
            ISNULL(SUM(CASE WHEN rdc.Date >= DATEADD(day, -29, CAST(GETDATE() AS date))
                            THEN rdc.Cost ELSE 0 END), 0)
                AS Last30DayCost,
            MAX(rdc.Currency)   AS Currency,
            COUNT(*)            AS DaysOfData
        FROM ResourceDailyCosts rdc
        INNER JOIN vw_ActiveResourceIds a ON a.ArmResourceId = rdc.ResourceArmId
        GROUP BY rdc.ResourceArmId;
        """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW vw_ResourceCostSummary;");
            migrationBuilder.Sql("""
        CREATE VIEW vw_ResourceCostSummary AS
        SELECT
            rdc.ResourceArmId,
            SUM(rdc.Cost) / (DATEDIFF(day, MIN(rdc.Date), CAST(GETDATE() AS date)) + 1)
                AS AvgDailyCost,
            SUM(rdc.Cost) / (DATEDIFF(day, MIN(rdc.Date), CAST(GETDATE() AS date)) + 1)
                * CAST(365.25 / 12 AS decimal(18,6))
                AS EstimatedMonthlyCost,
            MAX(rdc.Currency)   AS Currency,
            COUNT(*)            AS DaysOfData
        FROM ResourceDailyCosts rdc
        INNER JOIN vw_ActiveResourceIds a ON a.ArmResourceId = rdc.ResourceArmId
        GROUP BY rdc.ResourceArmId;
        """);
        }
    }
}
