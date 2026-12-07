using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingtagscopedbudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Budgets_SubscriptionId",
                table: "Budgets");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_SubscriptionId_Scope",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "ResourceGroupId",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "ResourceGroupName",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "SubscriptionId",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "SubscriptionName",
                table: "Budgets");

            migrationBuilder.AddColumn<Guid>(
                name: "OrganisationId",
                table: "Budgets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResourceGroupTargetsJson",
                table: "Budgets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubscriptionTargetsJson",
                table: "Budgets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagKey",
                table: "Budgets",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagValue",
                table: "Budgets",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_OrganisationId",
                table: "Budgets",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_TenancyId_Scope",
                table: "Budgets",
                columns: new[] { "TenancyId", "Scope" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Budgets_OrganisationId",
                table: "Budgets");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_TenancyId_Scope",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "OrganisationId",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "ResourceGroupTargetsJson",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "SubscriptionTargetsJson",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "TagKey",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "TagValue",
                table: "Budgets");

            migrationBuilder.AddColumn<string>(
                name: "ResourceGroupId",
                table: "Budgets",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResourceGroupName",
                table: "Budgets",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubscriptionId",
                table: "Budgets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubscriptionName",
                table: "Budgets",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_SubscriptionId",
                table: "Budgets",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_SubscriptionId_Scope",
                table: "Budgets",
                columns: new[] { "SubscriptionId", "Scope" });
        }
    }
}
