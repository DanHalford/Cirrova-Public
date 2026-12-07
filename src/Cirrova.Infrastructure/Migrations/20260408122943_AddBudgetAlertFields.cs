using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBudgetAlertFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AlertRecipientUserIdsJson",
                table: "Budgets",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AlertThresholdsJson",
                table: "Budgets",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastAlertedPeriodStart",
                table: "Budgets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastAlertedThreshold",
                table: "Budgets",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlertRecipientUserIdsJson",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "AlertThresholdsJson",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "LastAlertedPeriodStart",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "LastAlertedThreshold",
                table: "Budgets");
        }
    }
}
