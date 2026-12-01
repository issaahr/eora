using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddImportBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppliedFingerprint",
                table: "IngestionMovementReferences",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TransactionId",
                table: "IngestionMovementReferences",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ImportBatches",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatches", x => new { x.WorkspaceId, x.Id });
                    table.ForeignKey(
                        name: "FK_ImportBatches_IngestionSources_WorkspaceId_SourceId",
                        columns: x => new { x.WorkspaceId, x.SourceId },
                        principalTable: "IngestionSources",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImportBatchItems",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Issues = table.Column<string>(type: "text", nullable: true),
                    TransactionId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatchItems", x => new { x.WorkspaceId, x.BatchId, x.Number });
                    table.CheckConstraint("CK_ImportBatchItems_Status", "\"Status\" IN ('Pending', 'Imported', 'AlreadyImported', 'Provisional', 'NeedsReview', 'PossibleDuplicate', 'Invalid', 'Failed')");
                    table.ForeignKey(
                        name: "FK_ImportBatchItems_ImportBatches_WorkspaceId_BatchId",
                        columns: x => new { x.WorkspaceId, x.BatchId },
                        principalTable: "ImportBatches",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_Id",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IngestionMovementReferences_WorkspaceId_TransactionId",
                table: "IngestionMovementReferences",
                columns: new[] { "WorkspaceId", "TransactionId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_IngestionMovementReferences_Applied",
                table: "IngestionMovementReferences",
                sql: "\"TransactionId\" IS NULL OR \"AppliedFingerprint\" IS NOT NULL");

            // The unique index can cover legacy rows whose workspace is null. A composite
            // EF alternate key would make WorkspaceId required on those rows.
            migrationBuilder.Sql("""
                ALTER TABLE "IngestionMovementReferences" ADD CONSTRAINT "FK_IngestionMovementReferences_Workspace_Transaction"
                FOREIGN KEY ("WorkspaceId", "TransactionId") REFERENCES "Transactions" ("WorkspaceId", "Id")
                ON DELETE SET NULL ("TransactionId");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_WorkspaceId_CreatedAt_Id",
                table: "ImportBatches",
                columns: new[] { "WorkspaceId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_WorkspaceId_SourceId",
                table: "ImportBatches",
                columns: new[] { "WorkspaceId", "SourceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IngestionMovementReferences_Workspace_Transaction",
                table: "IngestionMovementReferences");

            migrationBuilder.DropTable(
                name: "ImportBatchItems");

            migrationBuilder.DropTable(
                name: "ImportBatches");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_Id",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_IngestionMovementReferences_WorkspaceId_TransactionId",
                table: "IngestionMovementReferences");

            migrationBuilder.DropCheckConstraint(
                name: "CK_IngestionMovementReferences_Applied",
                table: "IngestionMovementReferences");

            migrationBuilder.DropColumn(
                name: "AppliedFingerprint",
                table: "IngestionMovementReferences");

            migrationBuilder.DropColumn(
                name: "TransactionId",
                table: "IngestionMovementReferences");
        }
    }
}
