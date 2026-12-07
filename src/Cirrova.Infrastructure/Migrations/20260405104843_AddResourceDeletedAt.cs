using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddResourceDeletedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "VirtualMachineScaleSets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "VirtualMachines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "StorageAccounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "SqlDatabases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Resources",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "RedisCaches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "RecoveryServicesVaults",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "PublicIpAddresses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "PrivateEndpoints",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "ManagedDisks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "LogicApps",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "LogAnalyticsWorkspaces",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "FrontDoors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "DiskSnapshots",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "BackupVaults",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "AppServices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "AppServicePlans",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "PrivateEndpoints");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "LogicApps");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "LogAnalyticsWorkspaces");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "FrontDoors");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "DiskSnapshots");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "BackupVaults");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "AppServicePlans");
        }
    }
}
