using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Changingsnapshotscheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OrganisationId",
                table: "SnapshotRuns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ScheduleIntervalHours",
                table: "Organisations",
                type: "int",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<int>(
                name: "ScheduleOffsetMinutes",
                table: "Organisations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRuns_OrganisationId",
                table: "SnapshotRuns",
                column: "OrganisationId");

            migrationBuilder.AddForeignKey(
                name: "FK_SnapshotRuns_Organisations_OrganisationId",
                table: "SnapshotRuns",
                column: "OrganisationId",
                principalTable: "Organisations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SnapshotRuns_Organisations_OrganisationId",
                table: "SnapshotRuns");

            migrationBuilder.DropIndex(
                name: "IX_SnapshotRuns_OrganisationId",
                table: "SnapshotRuns");

            migrationBuilder.DropColumn(
                name: "OrganisationId",
                table: "SnapshotRuns");

            migrationBuilder.DropColumn(
                name: "ScheduleIntervalHours",
                table: "Organisations");

            migrationBuilder.DropColumn(
                name: "ScheduleOffsetMinutes",
                table: "Organisations");
        }
    }
}
