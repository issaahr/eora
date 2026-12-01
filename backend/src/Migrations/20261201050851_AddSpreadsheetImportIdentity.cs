using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSpreadsheetImportIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "SpreadsheetKey",
                table: "ImportBatches",
                type: "bytea",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_WorkspaceId_SpreadsheetKey",
                table: "ImportBatches",
                columns: new[] { "WorkspaceId", "SpreadsheetKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ImportBatches_WorkspaceId_SpreadsheetKey",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "SpreadsheetKey",
                table: "ImportBatches");
        }
    }
}
