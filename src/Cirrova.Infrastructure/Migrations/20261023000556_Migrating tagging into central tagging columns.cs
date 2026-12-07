using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Migratingtaggingintocentraltaggingcolumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Tags",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "PrivateEndpoints");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "LogicApps");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "LogAnalyticsWorkspaces");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "KustoClusters");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "FunctionApps");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "FrontDoors");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "DiskSnapshots");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "CosmosDbAccounts");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "CognitiveServicesAccounts");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "BackupVaults");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "AksClusters");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "VirtualMachineScaleSets",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "VirtualMachines",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "StorageAccounts",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "SqlDatabases",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "Resources",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "RedisCaches",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "RecoveryServicesVaults",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "PublicIpAddresses",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "PrivateEndpoints",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "ManagedDisks",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "LogicApps",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "LogAnalyticsWorkspaces",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "KustoClusters",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "FunctionApps",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "FrontDoors",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "DiskSnapshots",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "CosmosDbAccounts",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "CognitiveServicesAccounts",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "BackupVaults",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "AppServices",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "AppServicePlans",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "AksClusters",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);
        }
    }
}
