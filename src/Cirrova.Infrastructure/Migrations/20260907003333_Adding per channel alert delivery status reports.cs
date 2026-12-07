using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingperchannelalertdeliverystatusreports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AlertRuleDeliveries_AlertRuleId_EntityId_EntityStateKey",
                table: "AlertRuleDeliveries");

            migrationBuilder.CreateIndex(
                name: "IX_AlertRuleDeliveries_AlertRuleId_AlertChannelId_EntityId_EntityStateKey",
                table: "AlertRuleDeliveries",
                columns: new[] { "AlertRuleId", "AlertChannelId", "EntityId", "EntityStateKey" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AlertRuleDeliveries_AlertRuleId_AlertChannelId_EntityId_EntityStateKey",
                table: "AlertRuleDeliveries");

            migrationBuilder.CreateIndex(
                name: "IX_AlertRuleDeliveries_AlertRuleId_EntityId_EntityStateKey",
                table: "AlertRuleDeliveries",
                columns: new[] { "AlertRuleId", "EntityId", "EntityStateKey" });
        }
    }
}
