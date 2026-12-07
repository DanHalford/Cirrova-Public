using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Recommendations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceArmId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ResourceName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EstimatedMonthlySaving = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DismissedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recommendations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_Category",
                table: "Recommendations",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_DismissedAt",
                table: "Recommendations",
                column: "DismissedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_ResourceArmId_Category",
                table: "Recommendations",
                columns: new[] { "ResourceArmId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_SubscriptionId",
                table: "Recommendations",
                column: "SubscriptionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Recommendations");
        }
    }
}
