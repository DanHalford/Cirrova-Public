using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Addingresourcetagsandmandatorytagpolicy : Migration
    {
        /// <summary>
        /// Every concrete (Table-per-Concrete-Type) resource table at the time of this migration.
        /// Fixed here deliberately: a migration must not change meaning if the model later grows.
        /// </summary>
        private static readonly string[] ResourceTables =
        [
            "AksClusters", "AppServicePlans", "AppServices", "BackupVaults", "CognitiveServicesAccounts",
            "CosmosDbAccounts", "DiskSnapshots", "FrontDoors", "FunctionApps", "Resources", "KustoClusters",
            "LogAnalyticsWorkspaces", "LogicApps", "ManagedDisks", "PrivateEndpoints", "PublicIpAddresses",
            "RecoveryServicesVaults", "RedisCaches", "SqlDatabases", "StorageAccounts", "VirtualMachines",
            "VirtualMachineScaleSets"
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RequiredTags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequiredTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequiredTags_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResourceTags",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArmResourceId = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    Value = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceTags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResourceTypeTagSupport",
                columns: table => new
                {
                    ArmResourceType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SupportsTags = table.Column<bool>(type: "bit", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceTypeTagSupport", x => x.ArmResourceType);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RequiredTags_OrganisationId_Key",
                table: "RequiredTags",
                columns: new[] { "OrganisationId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceTags_ArmResourceId",
                table: "ResourceTags",
                column: "ArmResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceTags_Key_Value",
                table: "ResourceTags",
                columns: new[] { "Key", "Value" });

            // Backfill ResourceTags from the JSON held in the Tags column of every concrete
            // resource table, so tag reporting works immediately rather than waiting for the
            // next collection run to repopulate it.
            //
            //  - Only active (not deleted) resources are copied; a deleted resource that
            //    reappears is re-synced by BulkUpsertAsync.
            //  - ISJSON / leading-brace guards stop a malformed or non-object Tags value from
            //    failing the whole migration; such rows are skipped.
            //  - Azure-internal "hidden-link:" tags are not user tags and are skipped.
            //  - Keys are de-duplicated case-insensitively (Azure forbids duplicates, but the
            //    JSON is not guaranteed to have been well formed).
            //  - Only string values (OPENJSON type 1) are copied.
            //  - Requires database compatibility level 130+ (OPENJSON / ISJSON); Azure SQL
            //    Database satisfies this.
            foreach (var table in ResourceTables)
            {
                migrationBuilder.Sql($@"
INSERT INTO [ResourceTags] ([ArmResourceId], [Key], [Value])
SELECT x.[ArmResourceId], x.[Key], x.[Value]
FROM (
    SELECT r.[ArmResourceId],
           LEFT(j.[key], 512) COLLATE SQL_Latin1_General_CP1_CI_AS AS [Key],
           LEFT(j.[value], 256) COLLATE SQL_Latin1_General_CP1_CI_AS AS [Value],
           ROW_NUMBER() OVER (
               PARTITION BY r.[ArmResourceId], LEFT(j.[key], 512) COLLATE SQL_Latin1_General_CP1_CI_AS
               ORDER BY j.[key]) AS rn
    FROM [{table}] r
    CROSS APPLY OPENJSON(
        CASE WHEN r.[Tags] IS NOT NULL AND ISJSON(r.[Tags]) = 1 AND LEFT(LTRIM(r.[Tags]), 1) = N'{{'
             THEN r.[Tags] ELSE N'{{}}' END) j
    WHERE r.[DeletedAt] IS NULL
      AND j.[type] = 1
      AND j.[key] NOT LIKE N'hidden-link:%'
) x
WHERE x.rn = 1;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RequiredTags");

            migrationBuilder.DropTable(
                name: "ResourceTags");

            migrationBuilder.DropTable(
                name: "ResourceTypeTagSupport");
        }
    }
}
