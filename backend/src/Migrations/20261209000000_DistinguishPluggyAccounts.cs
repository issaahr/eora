using Microsoft.EntityFrameworkCore.Migrations;

namespace Eora.Api.Migrations;

public partial class DistinguishPluggyAccounts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        WITH linked AS (
            SELECT l."WorkspaceId", l."AccountId", MAX(p."BankName") AS bank
            FROM "IngestionAccountLinks" l
            LEFT JOIN "PluggyConnections" p ON p."WorkspaceId" = l."WorkspaceId" AND p."SourceId" = l."SourceId"
            GROUP BY l."WorkspaceId", l."AccountId"
            HAVING COUNT(DISTINCT l."SourceId") = 1 AND COUNT(p."SourceId") = COUNT(*)
        )
        UPDATE "Accounts" a
        SET "Name" = CASE WHEN a."Kind" = 'CreditCard' THEN 'Cartão ' ELSE 'Conta ' END
            || COALESCE(NULLIF(TRIM(linked.bank), ''), 'Pluggy') || ' (#' || a."Id" || ')'
        FROM linked
        WHERE (a."WorkspaceId", a."Id") = (linked."WorkspaceId", linked."AccountId")
          AND (a."Kind", a."Name") IN (('CreditCard', 'Cartão Pluggy'), ('BankAccount', 'Conta Pluggy'));
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Os nomes fazem parte dos dados do usuário e continuam válidos com a aplicação anterior.
    }
}
