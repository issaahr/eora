using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class IsolatePersonalLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Accounts_AccountId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Accounts_DestinationAccountId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Categories_CategoryId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_AccountId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_CategoryId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_DestinationAccountId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_TransactionDate_Id",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_OwnerAndDate",
                table: "Transactions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ManualEntryReceipts",
                table: "ManualEntryReceipts");

            migrationBuilder.DropIndex(
                name: "IX_Categories_NormalizedName",
                table: "Categories");

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "Transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "ManualEntryReceipts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "Categories",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "Accounts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("""
                DO $migration$
                DECLARE
                    workspace_id uuid;
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Accounts")
                       OR EXISTS (SELECT 1 FROM "Categories")
                       OR EXISTS (SELECT 1 FROM "ManualEntryReceipts") THEN
                        workspace_id := NULLIF(current_setting('eora.existing_workspace_id', true), '')::uuid;
                        IF workspace_id IS NULL OR NOT EXISTS (
                            SELECT 1 FROM "PersonalWorkspaces" WHERE "Id" = workspace_id
                        ) THEN
                            RAISE EXCEPTION 'Indique um espaço pessoal existente em eora.existing_workspace_id antes de migrar o Livro-caixa.';
                        END IF;
                        UPDATE "Accounts" SET "WorkspaceId" = workspace_id;
                        UPDATE "Categories" SET "WorkspaceId" = workspace_id;
                        UPDATE "Transactions" SET "WorkspaceId" = workspace_id WHERE "AccountId" IS NOT NULL;
                        UPDATE "ManualEntryReceipts" SET "WorkspaceId" = workspace_id;
                    END IF;
                END $migration$;
                ALTER TABLE "Accounts" ALTER COLUMN "WorkspaceId" DROP DEFAULT;
                ALTER TABLE "Categories" ALTER COLUMN "WorkspaceId" DROP DEFAULT;
                ALTER TABLE "ManualEntryReceipts" ALTER COLUMN "WorkspaceId" DROP DEFAULT;
                """);

            migrationBuilder.AddPrimaryKey(
                name: "PK_ManualEntryReceipts",
                table: "ManualEntryReceipts",
                columns: new[] { "WorkspaceId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Categories_WorkspaceId_Id",
                table: "Categories",
                columns: new[] { "WorkspaceId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Accounts_WorkspaceId_Id",
                table: "Accounts",
                columns: new[] { "WorkspaceId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_AccountId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_CategoryId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_DestinationAccountId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "DestinationAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_TransactionDate_Id",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "TransactionDate", "Id" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_OwnerAndDate",
                table: "Transactions",
                sql: "(\"PersonId\" IS NOT NULL AND \"AccountId\" IS NULL AND \"TransactionDate\" IS NULL AND \"WorkspaceId\" IS NULL AND \"CategoryId\" IS NULL) OR (\"PersonId\" IS NULL AND \"AccountId\" IS NOT NULL AND \"TransactionDate\" IS NOT NULL AND \"WorkspaceId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_NormalizedName",
                table: "Categories",
                columns: new[] { "WorkspaceId", "NormalizedName" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_PersonalWorkspaces_WorkspaceId",
                table: "Accounts",
                column: "WorkspaceId",
                principalTable: "PersonalWorkspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_PersonalWorkspaces_WorkspaceId",
                table: "Categories",
                column: "WorkspaceId",
                principalTable: "PersonalWorkspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ManualEntryReceipts_PersonalWorkspaces_WorkspaceId",
                table: "ManualEntryReceipts",
                column: "WorkspaceId",
                principalTable: "PersonalWorkspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Accounts_WorkspaceId_AccountId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "AccountId" },
                principalTable: "Accounts",
                principalColumns: new[] { "WorkspaceId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Accounts_WorkspaceId_DestinationAccountId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "DestinationAccountId" },
                principalTable: "Accounts",
                principalColumns: new[] { "WorkspaceId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Categories_WorkspaceId_CategoryId",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "CategoryId" },
                principalTable: "Categories",
                principalColumns: new[] { "WorkspaceId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "Accounts", "Categories", "ManualEntryReceipts", "Transactions" IN ACCESS EXCLUSIVE MODE;

                DO $migration$
                BEGIN
                    IF (
                        SELECT COUNT(*) FROM (
                            SELECT "WorkspaceId" FROM "Accounts"
                            UNION
                            SELECT "WorkspaceId" FROM "Categories"
                            UNION
                            SELECT "WorkspaceId" FROM "ManualEntryReceipts"
                            UNION
                            SELECT "WorkspaceId" FROM "Transactions" WHERE "WorkspaceId" IS NOT NULL
                        ) AS occupied_workspaces
                    ) > 1 THEN
                        RAISE EXCEPTION 'Reversão bloqueada: o Livro-caixa contém dados de mais de um espaço pessoal.';
                    END IF;
                END $migration$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_PersonalWorkspaces_WorkspaceId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Categories_PersonalWorkspaces_WorkspaceId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_ManualEntryReceipts_PersonalWorkspaces_WorkspaceId",
                table: "ManualEntryReceipts");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Accounts_WorkspaceId_AccountId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Accounts_WorkspaceId_DestinationAccountId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Categories_WorkspaceId_CategoryId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_AccountId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_CategoryId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_DestinationAccountId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_TransactionDate_Id",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_OwnerAndDate",
                table: "Transactions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ManualEntryReceipts",
                table: "ManualEntryReceipts");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Categories_WorkspaceId_Id",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Categories_NormalizedName",
                table: "Categories");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Accounts_WorkspaceId_Id",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "ManualEntryReceipts");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "Accounts");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ManualEntryReceipts",
                table: "ManualEntryReceipts",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_AccountId",
                table: "Transactions",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CategoryId",
                table: "Transactions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationAccountId",
                table: "Transactions",
                column: "DestinationAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_TransactionDate_Id",
                table: "Transactions",
                columns: new[] { "TransactionDate", "Id" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_OwnerAndDate",
                table: "Transactions",
                sql: "(\"PersonId\" IS NOT NULL AND \"AccountId\" IS NULL AND \"TransactionDate\" IS NULL) OR (\"PersonId\" IS NULL AND \"AccountId\" IS NOT NULL AND \"TransactionDate\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_NormalizedName",
                table: "Categories",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Accounts_AccountId",
                table: "Transactions",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Accounts_DestinationAccountId",
                table: "Transactions",
                column: "DestinationAccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Categories_CategoryId",
                table: "Transactions",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
