using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class TrackPersonalProxyItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CurrentItemId",
                table: "PluggyConnections",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_PluggyConnections_SourceId",
                table: "PluggyConnections",
                column: "SourceId");

            migrationBuilder.CreateTable(
                name: "PluggyItemAlias",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluggyItemAlias", x => x.ItemId);
                    table.ForeignKey(
                        name: "FK_PluggyItemAlias_PluggyConnections_SourceId",
                        column: x => x.SourceId,
                        principalTable: "PluggyConnections",
                        principalColumn: "SourceId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO "PluggyItemAlias" ("ItemId", "SourceId") SELECT "ItemId", "SourceId" FROM "PluggyConnections"
                """);
            migrationBuilder.CreateIndex(
                name: "IX_PluggyItemAlias_SourceId",
                table: "PluggyItemAlias",
                column: "SourceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluggyItemAlias");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_PluggyConnections_SourceId",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "CurrentItemId",
                table: "PluggyConnections");
        }
    }
}
