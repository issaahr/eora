using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class IdentifyBankConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "InstitutionDeclared",
                table: "PluggyConnections",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "InstitutionKey",
                table: "PluggyConnections",
                type: "character varying(48)",
                maxLength: 48,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Profile",
                table: "PluggyConnections",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Profile",
                table: "PluggyConnectAttempts",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            // Before the widget, only the Sandbox CLI could create rows without connector metadata.
            // The institution still needs verification before any read. Named legacy rows have no channel evidence.
            migrationBuilder.Sql("""
                UPDATE "PluggyConnections" SET "Profile" = 'PluggySandbox'
                WHERE "ConnectorId" IS NULL AND "BankName" IS NULL
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PluggyConnections_WorkspaceId_InstitutionKey",
                table: "PluggyConnections",
                columns: new[] { "WorkspaceId", "InstitutionKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PluggyConnections_WorkspaceId_InstitutionKey",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "InstitutionDeclared",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "InstitutionKey",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "Profile",
                table: "PluggyConnections");

            migrationBuilder.DropColumn(
                name: "Profile",
                table: "PluggyConnectAttempts");
        }
    }
}
