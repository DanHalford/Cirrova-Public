using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveResourceMetricDataPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceMetricDataPoints");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResourceMetricDataPoints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Average = table.Column<double>(type: "float", nullable: true),
                    Maximum = table.Column<double>(type: "float", nullable: true),
                    MetricName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Minimum = table.Column<double>(type: "float", nullable: true),
                    PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResourceArmId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Total = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceMetricDataPoints", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceMetricDataPoints_ResourceArmId_MetricName_PeriodStart",
                table: "ResourceMetricDataPoints",
                columns: new[] { "ResourceArmId", "MetricName", "PeriodStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceMetricDataPoints_ResourceArmId_MetricName_PeriodStart_PeriodEnd",
                table: "ResourceMetricDataPoints",
                columns: new[] { "ResourceArmId", "MetricName", "PeriodStart", "PeriodEnd" });
        }
    }
}
