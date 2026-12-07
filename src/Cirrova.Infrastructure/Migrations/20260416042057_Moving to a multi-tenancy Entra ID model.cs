using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MovingtoamultitenancyEntraIDmodel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EntraClientId",
                table: "OrganisationSsoConfigs");

            migrationBuilder.DropColumn(
                name: "EntraClientSecretProtected",
                table: "OrganisationSsoConfigs");

            migrationBuilder.CreateIndex(
                name: "IX_OrganisationSsoConfigs_EntraTenantId",
                table: "OrganisationSsoConfigs",
                column: "EntraTenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrganisationSsoConfigs_EntraTenantId",
                table: "OrganisationSsoConfigs");

            migrationBuilder.AddColumn<string>(
                name: "EntraClientId",
                table: "OrganisationSsoConfigs",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EntraClientSecretProtected",
                table: "OrganisationSsoConfigs",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");
        }
    }
}
