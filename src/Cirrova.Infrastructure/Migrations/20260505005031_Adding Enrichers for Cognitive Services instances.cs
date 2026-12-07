using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddingEnrichersforCognitiveServicesinstances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CognitiveServicesAccounts",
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
                    FirstSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SkuName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Endpoint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PublicNetworkAccess = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CustomSubDomainName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TotalCallsTotal = table.Column<double>(type: "float", nullable: true),
                    SuccessfulCallsTotal = table.Column<double>(type: "float", nullable: true),
                    TotalErrorsTotal = table.Column<double>(type: "float", nullable: true),
                    BlockedCallsTotal = table.Column<double>(type: "float", nullable: true),
                    TotalTokenCallsTotal = table.Column<double>(type: "float", nullable: true),
                    LatencyAvg = table.Column<double>(type: "float", nullable: true),
                    LatencyP95 = table.Column<double>(type: "float", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CognitiveServicesAccounts", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CognitiveServicesAccounts_ArmResourceType",
                table: "CognitiveServicesAccounts",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_CognitiveServicesAccounts_Id",
                table: "CognitiveServicesAccounts",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CognitiveServicesAccounts");
        }
    }
}
