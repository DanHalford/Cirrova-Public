using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AlertingforfailedAzurecredentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CredentialFailureNotifiedAt",
                table: "AzureTenancies",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CredentialLastChecked",
                table: "AzureTenancies",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CredentialLastError",
                table: "AzureTenancies",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CredentialStatus",
                table: "AzureTenancies",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CredentialFailureNotifiedAt",
                table: "AzureTenancies");

            migrationBuilder.DropColumn(
                name: "CredentialLastChecked",
                table: "AzureTenancies");

            migrationBuilder.DropColumn(
                name: "CredentialLastError",
                table: "AzureTenancies");

            migrationBuilder.DropColumn(
                name: "CredentialStatus",
                table: "AzureTenancies");
        }
    }
}
