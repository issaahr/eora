using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddIngestionReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IngestionSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngestionSources", x => x.Id);
                    table.UniqueConstraint("AK_IngestionSources_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                    table.CheckConstraint("CK_IngestionSources_Kind", " \"Kind\" IN ('BankConnection', 'SpreadsheetBatch') ");
                    table.ForeignKey(
                        name: "FK_IngestionSources_PersonalWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "PersonalWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IngestionAccountLinks",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalAccountRef = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    AccountId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngestionAccountLinks", x => new { x.WorkspaceId, x.SourceId, x.ExternalAccountRef });
                    table.ForeignKey(
                        name: "FK_IngestionAccountLinks_Accounts_WorkspaceId_AccountId",
                        columns: x => new { x.WorkspaceId, x.AccountId },
                        principalTable: "Accounts",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IngestionAccountLinks_IngestionSources_WorkspaceId_SourceId",
                        columns: x => new { x.WorkspaceId, x.SourceId },
                        principalTable: "IngestionSources",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IngestionMovementReferences",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalAccountRef = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    ExternalMovementRef = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngestionMovementReferences", x => new { x.WorkspaceId, x.SourceId, x.ExternalAccountRef, x.ExternalMovementRef });
                    table.ForeignKey(
                        name: "FK_IngestionMovementReferences_IngestionAccountLinks_Workspace~",
                        columns: x => new { x.WorkspaceId, x.SourceId, x.ExternalAccountRef },
                        principalTable: "IngestionAccountLinks",
                        principalColumns: new[] { "WorkspaceId", "SourceId", "ExternalAccountRef" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IngestionAccountLinks_WorkspaceId_AccountId",
                table: "IngestionAccountLinks",
                columns: new[] { "WorkspaceId", "AccountId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IngestionMovementReferences");

            migrationBuilder.DropTable(
                name: "IngestionAccountLinks");

            migrationBuilder.DropTable(
                name: "IngestionSources");
        }
    }
}
