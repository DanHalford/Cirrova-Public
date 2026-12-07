using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLogicAppMetricsAndFunctionAppTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── Logic Apps — add run-health and latency columns ──────────────
            migrationBuilder.AddColumn<string>(
                name: "State",
                table: "LogicApps",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RunsStartedTotal",
                table: "LogicApps",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RunsSucceededTotal",
                table: "LogicApps",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RunsFailedTotal",
                table: "LogicApps",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RunsThrottledTotal",
                table: "LogicApps",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ActionLatencyAvgMs",
                table: "LogicApps",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TriggerLatencyAvgMs",
                table: "LogicApps",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "LogicApps",
                type: "datetime2",
                nullable: true);

            // ── Function Apps — new TPC table ────────────────────────────────
            migrationBuilder.CreateTable(
                name: "FunctionApps",
                columns: table => new
                {
                    ArmResourceId        = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id                   = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId       = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName     = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup        = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId      = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name                 = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType      = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location             = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags                 = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties           = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FirstSeenAt          = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeletedAt            = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AppServicePlanName   = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    PricingTier          = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Kind                 = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CpuPercentAvg        = table.Column<double>(type: "float", nullable: true),
                    CpuPercentP95        = table.Column<double>(type: "float", nullable: true),
                    CpuPercentMax        = table.Column<double>(type: "float", nullable: true),
                    MemoryWorkingSetMbAvg       = table.Column<double>(type: "float", nullable: true),
                    MemoryWorkingSetMbP95       = table.Column<double>(type: "float", nullable: true),
                    MemoryWorkingSetMbMax       = table.Column<double>(type: "float", nullable: true),
                    FunctionExecutionCountTotal = table.Column<long>(type: "bigint", nullable: true),
                    FunctionExecutionUnitsTotal = table.Column<double>(type: "float", nullable: true),
                    MetricsCollectedAt          = table.Column<DateTime>(type: "datetime2", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FunctionApps", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FunctionApps_ArmResourceType",
                table: "FunctionApps",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_FunctionApps_Id",
                table: "FunctionApps",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FunctionApps");

            migrationBuilder.DropColumn(name: "State",               table: "LogicApps");
            migrationBuilder.DropColumn(name: "RunsStartedTotal",    table: "LogicApps");
            migrationBuilder.DropColumn(name: "RunsSucceededTotal",  table: "LogicApps");
            migrationBuilder.DropColumn(name: "RunsFailedTotal",     table: "LogicApps");
            migrationBuilder.DropColumn(name: "RunsThrottledTotal",  table: "LogicApps");
            migrationBuilder.DropColumn(name: "ActionLatencyAvgMs",  table: "LogicApps");
            migrationBuilder.DropColumn(name: "TriggerLatencyAvgMs", table: "LogicApps");
            migrationBuilder.DropColumn(name: "MetricsCollectedAt",  table: "LogicApps");
        }
    }
}
