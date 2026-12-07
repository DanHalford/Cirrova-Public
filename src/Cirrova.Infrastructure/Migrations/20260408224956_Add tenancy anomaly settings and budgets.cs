using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addtenancyanomalysettingsandbudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SubscriptionName",
                table: "Budgets",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(260)",
                oldMaxLength: 260);

            migrationBuilder.AlterColumn<string>(
                name: "SubscriptionId",
                table: "Budgets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<Guid>(
                name: "TenancyId",
                table: "Budgets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenancyName",
                table: "Budgets",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AnomalyMinDailyIncrease",
                table: "AzureTenancies",
                type: "decimal(18,4)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AnomalyMinPercentageIncrease",
                table: "AzureTenancies",
                type: "decimal(5,4)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_TenancyId",
                table: "Budgets",
                column: "TenancyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Budgets_TenancyId",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "TenancyId",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "TenancyName",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "AnomalyMinDailyIncrease",
                table: "AzureTenancies");

            migrationBuilder.DropColumn(
                name: "AnomalyMinPercentageIncrease",
                table: "AzureTenancies");

            migrationBuilder.AlterColumn<string>(
                name: "SubscriptionName",
                table: "Budgets",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(260)",
                oldMaxLength: 260,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SubscriptionId",
                table: "Budgets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }
    }
}
