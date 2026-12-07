using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingresourcemonitoringsupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AverageResponseTimeMs",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentAvg",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentMax",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryWorkingSetMbAvg",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryWorkingSetMbMax",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "AppServices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RequestsPerHour",
                table: "AppServices",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SqlDatabases",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ServerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Edition = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ServiceObjective = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaxSizeGb = table.Column<int>(type: "int", nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "float", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "float", nullable: true),
                    DtuPercentAvg = table.Column<double>(type: "float", nullable: true),
                    StoragePercent = table.Column<double>(type: "float", nullable: true),
                    ConnectionsSuccessful = table.Column<long>(type: "bigint", nullable: true),
                    Deadlocks = table.Column<long>(type: "bigint", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SqlDatabases", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SqlDatabases_ArmResourceType",
                table: "SqlDatabases",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_SqlDatabases_Id",
                table: "SqlDatabases",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "AverageResponseTimeMs",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "CpuPercentAvg",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "CpuPercentMax",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "MemoryWorkingSetMbAvg",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "MemoryWorkingSetMbMax",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "RequestsPerHour",
                table: "AppServices");
        }
    }
}
