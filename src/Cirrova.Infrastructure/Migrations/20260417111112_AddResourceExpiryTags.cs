using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddResourceExpiryTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "VirtualMachineScaleSets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "VirtualMachineScaleSets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "VirtualMachines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "VirtualMachines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "StorageAccounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "StorageAccounts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "SqlDatabases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "SqlDatabases",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "Resources",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "Resources",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "RedisCaches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "RedisCaches",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "RecoveryServicesVaults",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "RecoveryServicesVaults",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "PublicIpAddresses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "PublicIpAddresses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "PrivateEndpoints",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "PrivateEndpoints",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "ManagedDisks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "ManagedDisks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "LogicApps",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "LogicApps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "LogAnalyticsWorkspaces",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "LogAnalyticsWorkspaces",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "KustoClusters",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "KustoClusters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "FunctionApps",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "FunctionApps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "FrontDoors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "FrontDoors",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "DiskSnapshots",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "DiskSnapshots",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "CosmosDbAccounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "CosmosDbAccounts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "BackupVaults",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "BackupVaults",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ExpiryTagName",
                table: "AzureTenancies",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "AppServices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "AppServices",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "AppServicePlans",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "AppServicePlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "AksClusters",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExpiryTagInvalid",
                table: "AksClusters",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "PrivateEndpoints");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "PrivateEndpoints");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "LogicApps");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "LogicApps");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "LogAnalyticsWorkspaces");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "LogAnalyticsWorkspaces");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "KustoClusters");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "KustoClusters");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "FunctionApps");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "FunctionApps");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "FrontDoors");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "FrontDoors");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "DiskSnapshots");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "DiskSnapshots");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "CosmosDbAccounts");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "CosmosDbAccounts");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "BackupVaults");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "BackupVaults");

            migrationBuilder.DropColumn(
                name: "ExpiryTagName",
                table: "AzureTenancies");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "AksClusters");

            migrationBuilder.DropColumn(
                name: "ExpiryTagInvalid",
                table: "AksClusters");
        }
    }
}
