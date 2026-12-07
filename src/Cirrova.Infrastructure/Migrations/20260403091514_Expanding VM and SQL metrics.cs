using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExpandingVMandSQLmetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "DiskReadBytesPerSecAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskReadBytesPerSecP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskReadOpsPerSecAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskReadOpsPerSecP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskWriteBytesPerSecAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskWriteBytesPerSecP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskWriteOpsPerSecAvg",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DiskWriteOpsPerSecP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "NetworkInMbTotal",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "NetworkOutMbTotal",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataIoPercentAvg",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataIoPercentMax",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataIoPercentP95",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PurchasingModel",
                table: "SqlDatabases",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SqlInstanceCpuPercentAvg",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SqlInstanceCpuPercentMax",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SqlInstanceCpuPercentP95",
                table: "SqlDatabases",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiskReadBytesPerSecAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskReadBytesPerSecP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskReadOpsPerSecAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskReadOpsPerSecP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskWriteBytesPerSecAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskWriteBytesPerSecP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskWriteOpsPerSecAvg",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DiskWriteOpsPerSecP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "NetworkInMbTotal",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "NetworkOutMbTotal",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "DataIoPercentAvg",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "DataIoPercentMax",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "DataIoPercentP95",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "PurchasingModel",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "SqlInstanceCpuPercentAvg",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "SqlInstanceCpuPercentMax",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "SqlInstanceCpuPercentP95",
                table: "SqlDatabases");
        }
    }
}
