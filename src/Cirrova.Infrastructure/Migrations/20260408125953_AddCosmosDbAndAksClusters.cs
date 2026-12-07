using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCosmosDbAndAksClusters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AksClusters",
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
                    FirstSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    KubernetesVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProvisioningState = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NodePoolCount = table.Column<int>(type: "int", nullable: true),
                    SystemNodePoolVmSize = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NetworkPlugin = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "float", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "float", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "float", nullable: true),
                    MemoryRssPercentAvg = table.Column<double>(type: "float", nullable: true),
                    MemoryRssPercentP95 = table.Column<double>(type: "float", nullable: true),
                    MemoryRssPercentMax = table.Column<double>(type: "float", nullable: true),
                    NodeCountAvg = table.Column<double>(type: "float", nullable: true),
                    NodeCountMax = table.Column<double>(type: "float", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AksClusters", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "CosmosDbAccounts",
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
                    FirstSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApiKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ConsistencyLevel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsServerless = table.Column<bool>(type: "bit", nullable: false),
                    GeoReplicationRegionCount = table.Column<int>(type: "int", nullable: true),
                    TotalRequestUnitsTotal = table.Column<double>(type: "float", nullable: true),
                    NormalizedRuConsumptionAvg = table.Column<double>(type: "float", nullable: true),
                    NormalizedRuConsumptionMax = table.Column<double>(type: "float", nullable: true),
                    DataUsageGbAvg = table.Column<double>(type: "float", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CosmosDbAccounts", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AksClusters_ArmResourceType",
                table: "AksClusters",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_AksClusters_Id",
                table: "AksClusters",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CosmosDbAccounts_ArmResourceType",
                table: "CosmosDbAccounts",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_CosmosDbAccounts_Id",
                table: "CosmosDbAccounts",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AksClusters");

            migrationBuilder.DropTable(
                name: "CosmosDbAccounts");
        }
    }
}
