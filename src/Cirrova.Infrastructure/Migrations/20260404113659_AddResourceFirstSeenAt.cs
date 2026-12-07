using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddResourceFirstSeenAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "VirtualMachineScaleSets",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "VirtualMachines",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "StorageAccounts",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "SqlDatabases",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "Resources",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "RedisCaches",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "RecoveryServicesVaults",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "PublicIpAddresses",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "PrivateEndpoints",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "ManagedDisks",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "LogicApps",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "LogAnalyticsWorkspaces",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "FrontDoors",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "DiskSnapshots",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "BackupVaults",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "AppServices",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "AppServicePlans",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "PrivateEndpoints");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "LogicApps");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "LogAnalyticsWorkspaces");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "FrontDoors");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "DiskSnapshots");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "BackupVaults");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "AppServicePlans");
        }
    }
}
