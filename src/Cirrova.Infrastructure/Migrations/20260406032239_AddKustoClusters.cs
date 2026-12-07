using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddKustoClusters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KustoClusters",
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
                    Sku = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Tier = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    State = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "float", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "float", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "float", nullable: true),
                    IngestionLatencySecAvg = table.Column<double>(type: "float", nullable: true),
                    IngestionLatencySecP95 = table.Column<double>(type: "float", nullable: true),
                    IngestionLatencySecMax = table.Column<double>(type: "float", nullable: true),
                    IngestionUtilizationAvg = table.Column<double>(type: "float", nullable: true),
                    IngestionUtilizationMax = table.Column<double>(type: "float", nullable: true),
                    CacheUtilizationAvg = table.Column<double>(type: "float", nullable: true),
                    CacheUtilizationMax = table.Column<double>(type: "float", nullable: true),
                    QueryDurationMsAvg = table.Column<double>(type: "float", nullable: true),
                    QueryDurationMsP95 = table.Column<double>(type: "float", nullable: true),
                    QueryDurationMsMax = table.Column<double>(type: "float", nullable: true),
                    ThrottledQueriesTotal = table.Column<double>(type: "float", nullable: true),
                    MaterializedViewAgeMinsAvg = table.Column<double>(type: "float", nullable: true),
                    MaterializedViewAgeMinsMax = table.Column<double>(type: "float", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KustoClusters", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KustoClusters_ArmResourceType",
                table: "KustoClusters",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_KustoClusters_Id",
                table: "KustoClusters",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KustoClusters");
        }
    }
}
