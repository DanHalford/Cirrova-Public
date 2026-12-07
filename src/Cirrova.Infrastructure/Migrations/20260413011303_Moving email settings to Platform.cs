using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MovingemailsettingstoPlatform : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmailSenderAddress",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "EmailSenderDisplayName",
                table: "Organisations");

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    EmailSenderAddress = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    EmailSenderDisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformSettings");

            migrationBuilder.AddColumn<string>(
                name: "EmailSenderAddress",
                table: "Organisations",
                type: "nvarchar(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmailSenderDisplayName",
                table: "Organisations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }
    }
}
