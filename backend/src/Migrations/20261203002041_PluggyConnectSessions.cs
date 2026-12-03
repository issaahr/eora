using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class PluggyConnectSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "PluggyConnections",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ConnectorId",
                table: "PluggyConnections",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PluggyConnectAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ObservedItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluggyConnectAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluggyConnectAttempts_PersonalWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "PersonalWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluggyConnections_WorkspaceId_ConnectorId",
                table: "PluggyConnections",
                columns: new[] { "WorkspaceId", "ConnectorId" });

            migrationBuilder.CreateIndex(
                name: "IX_PluggyConnectAttempts_ExpiresAt",
                table: "PluggyConnectAttempts",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_PluggyConnectAttempts_WorkspaceId",
                table: "PluggyConnectAttempts",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluggyConnectAttempts");

            migrationBuilder.DropIndex(
                name: "IX_PluggyConnections_WorkspaceId_ConnectorId",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "ConnectorId",
                table: "PluggyConnections");
        }
    }
}
