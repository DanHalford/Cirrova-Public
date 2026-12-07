using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddingAppServicePlanmetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "CpuPercentAvg",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CpuPercentMax",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataInMbTotal",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataOutMbTotal",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "HttpQueueLengthAvg",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryPercentAvg",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MemoryPercentMax",
                table: "AppServicePlans",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MetricsCollectedAt",
                table: "AppServicePlans",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CpuPercentAvg",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "CpuPercentMax",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "DataInMbTotal",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "DataOutMbTotal",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "HttpQueueLengthAvg",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "MemoryPercentAvg",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "MemoryPercentMax",
                table: "AppServicePlans");

            migrationBuilder.DropColumn(
                name: "MetricsCollectedAt",
                table: "AppServicePlans");
        }
    }
}
