using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSqlDatabaseCapacityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AutoPauseDelayMinutes",
                table: "SqlDatabases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MinVCores",
                table: "SqlDatabases",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SkuCapacity",
                table: "SqlDatabases",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AutoPauseDelayMinutes",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "MinVCores",
                table: "SqlDatabases");

            migrationBuilder.DropColumn(
                name: "SkuCapacity",
                table: "SqlDatabases");
        }
    }
}
