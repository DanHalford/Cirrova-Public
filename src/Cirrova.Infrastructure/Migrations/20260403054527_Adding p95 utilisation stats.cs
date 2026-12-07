using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingp95utilisationstats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AvailableMemoryMbP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "VirtualMachines",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DtuPercentMax",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DtuPercentP95",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ReadBytesPerSecP95",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ReadOpsPerSecP95",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WriteBytesPerSecP95",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WriteOpsPerSecP95",
                table: "ManagedDisks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryWorkingSetMbP95",
                table: "AppServices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentP95",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "HttpQueueLengthMax",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "HttpQueueLengthP95",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryPercentP95",
                table: "AppServicePlans",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvailableMemoryMbP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "DtuPercentMax",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "DtuPercentP95",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "ReadBytesPerSecP95",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "ReadOpsPerSecP95",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "WriteBytesPerSecP95",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "WriteOpsPerSecP95",
                table: "ManagedDisks");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "MemoryWorkingSetMbP95",
                table: "AppServices");

            migrationBuilder.DropColumn(
                name: "CpuPercentP95",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "HttpQueueLengthMax",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "HttpQueueLengthP95",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "MemoryPercentP95",
                table: "AppServicePlans");
        }
    }
}
