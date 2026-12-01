using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class ClassifyLedgerAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Accounts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unclassified");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Kind",
                table: "Accounts",
                sql: " \"Kind\" IN ('Unclassified', 'BankAccount', 'CreditCard') ");

            migrationBuilder.Sql("""
                UPDATE "Accounts" AS account
                SET "Kind" = classified."Kind"
                FROM (
                    SELECT "WorkspaceId", "AccountId", min("Kind") AS "Kind"
                    FROM "IngestionAccountLinks"
                    WHERE "Kind" <> 'Unclassified'
                    GROUP BY "WorkspaceId", "AccountId"
                    HAVING count(DISTINCT "Kind") = 1
                ) AS classified
                WHERE account."WorkspaceId" = classified."WorkspaceId" AND account."Id" = classified."AccountId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Kind",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Accounts");
        }
    }
}
