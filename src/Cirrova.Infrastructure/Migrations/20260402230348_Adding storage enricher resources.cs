using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingstorageenricherresources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccessTier",
                table: "StorageAccounts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "StorageAccounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SkuName",
                table: "StorageAccounts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TransactionsTotal",
                table: "StorageAccounts",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "UsedCapacityBytesAvg",
                table: "StorageAccounts",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "ManagedDisks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ReadBytesPerSecAvg",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ReadOpsPerSecAvg",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WriteBytesPerSecAvg",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WriteOpsPerSecAvg",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BackupVaults",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StorageRedundancy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupVaults", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "DiskSnapshots",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SizeGb = table.Column<int>(type: "int", nullable: true),
                    StorageType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SourceDiskArmId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsIncremental = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiskSnapshots", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "LogAnalyticsWorkspaces",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SkuName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RetentionDays = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogAnalyticsWorkspaces", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "RecoveryServicesVaults",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tags = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SkuName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecoveryServicesVaults", x => x.ArmResourceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BackupVaults_ArmResourceType",
                table: "BackupVaults",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_BackupVaults_Id",
                table: "BackupVaults",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiskSnapshots_ArmResourceType",
                table: "DiskSnapshots",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_DiskSnapshots_Id",
                table: "DiskSnapshots",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogAnalyticsWorkspaces_ArmResourceType",
                table: "LogAnalyticsWorkspaces",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_LogAnalyticsWorkspaces_Id",
                table: "LogAnalyticsWorkspaces",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryServicesVaults_ArmResourceType",
                table: "RecoveryServicesVaults",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryServicesVaults_Id",
                table: "RecoveryServicesVaults",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BackupVaults");

            migrationBuilder.DropTable(
                name: "DiskSnapshots");

            migrationBuilder.DropTable(
                name: "LogAnalyticsWorkspaces");

            migrationBuilder.DropTable(
                name: "RecoveryServicesVaults");

            migrationBuilder.DropColumn(
                name: "AccessTier",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "SkuName",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "TransactionsTotal",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "UsedCapacityBytesAvg",
                table: "StorageAccounts");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "ReadBytesPerSecAvg",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "ReadOpsPerSecAvg",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "WriteBytesPerSecAvg",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "WriteOpsPerSecAvg",
                table: "ManagedDisks");
        }
    }
}
