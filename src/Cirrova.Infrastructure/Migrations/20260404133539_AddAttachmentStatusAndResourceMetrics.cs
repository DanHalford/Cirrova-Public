using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttachmentStatusAndResourceMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "CpuPercentAvg",
                table: "VirtualMachineScaleSets",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentMax",
                table: "VirtualMachineScaleSets",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "VirtualMachineScaleSets",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "VirtualMachineScaleSets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "NetworkInMbTotal",
                table: "VirtualMachineScaleSets",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "NetworkOutMbTotal",
                table: "VirtualMachineScaleSets",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentAvg",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentMax",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "RedisCaches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "OperationsPerSecAvg",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "OperationsPerSecP95",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "UsedMemoryPercentAvg",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "UsedMemoryPercentMax",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "UsedMemoryPercentP95",
                table: "RedisCaches",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAttached",
                table: "PublicIpAddresses",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiskState",
                table: "ManagedDisks",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CpuPercentAvg",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "CpuPercentMax",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "NetworkInMbTotal",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "NetworkOutMbTotal",
                table: "VirtualMachineScaleSets");

            migrationBuilder.DropColumn(
                name: "CpuPercentAvg",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "CpuPercentMax",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "OperationsPerSecAvg",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "OperationsPerSecP95",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "UsedMemoryPercentAvg",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "UsedMemoryPercentMax",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "UsedMemoryPercentP95",
                table: "RedisCaches");

            migrationBuilder.DropColumn(
                name: "IsAttached",
                table: "PublicIpAddresses");

            migrationBuilder.DropColumn(
                name: "DiskState",
                table: "ManagedDisks");
        }
    }
}
