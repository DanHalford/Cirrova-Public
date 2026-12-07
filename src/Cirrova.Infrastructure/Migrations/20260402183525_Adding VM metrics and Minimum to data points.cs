using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddingVMmetricsandMinimumtodatapoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AvailableMemoryMbAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "AvailableMemoryMbMin",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentMax",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "VirtualMachines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Minimum",
                table: "ResourceMetricDataPoints",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvailableMemoryMbAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "AvailableMemoryMbMin",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "CpuPercentAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "CpuPercentMax",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "Minimum",
                table: "ResourceMetricDataPoints");
        }
    }
}
