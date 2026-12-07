using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingmetricdatapoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResourceMetricDataPoints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceArmId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MetricName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Average = table.Column<double>(type: "float", nullable: true),
                    Maximum = table.Column<double>(type: "float", nullable: true),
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceMetricDataPoints");
        }
    }
}
