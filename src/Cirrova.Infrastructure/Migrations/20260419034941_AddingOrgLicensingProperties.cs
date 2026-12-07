using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddingOrgLicensingProperties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SaasIsTrial",
                table: "Organisations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SaasLicenceLevel",
                table: "Organisations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SaasTrialStartedAt",
                table: "Organisations",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SaasIsTrial",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasLicenceLevel",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "SaasTrialStartedAt",
                table: "Organisations");
        }
    }
}
