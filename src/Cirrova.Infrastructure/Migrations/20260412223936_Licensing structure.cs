using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Licensingstructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SaasIsMultiOrg",
                table: "Organisations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SaasIsWhiteLabel",
                table: "Organisations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SaasLicenceExpiresAt",
                table: "Organisations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SaasMaxResources",
                table: "Organisations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SaasMaxTenancies",
                table: "Organisations",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SaasIsMultiOrg",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasIsWhiteLabel",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasLicenceExpiresAt",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasMaxResources",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasMaxTenancies",
                table: "Organisations");
        }
    }
}
