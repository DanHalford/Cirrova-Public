using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCostAnomalies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CostAnomalies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceArmId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ResourceName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BaselineDailyAverage = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    AnomalyDailyAverage = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    AnomalyStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AcknowledgedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostAnomalies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_ResourceArmId_Status",
                table: "CostAnomalies",
                columns: new[] { "ResourceArmId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_Status",
                table: "CostAnomalies",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_SubscriptionId",
                table: "CostAnomalies",
                column: "SubscriptionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CostAnomalies");
        }
    }
}
