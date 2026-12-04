using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eora.Api.Migrations
{
    /// <inheritdoc />
    public partial class PreserveStrickenImportedEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsStricken",
                table: "Transactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TransferIsStricken",
                table: "SavingsContributions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_Id_IsStricken",
                table: "Transactions",
                columns: new[] { "Id", "IsStricken" },
                unique: true);

            // A chave composta impede que o aporte e a ação de riscar vençam a mesma corrida.
            migrationBuilder.AddForeignKey(
                name: "FK_SavingsContributions_VisibleTransfer",
                table: "SavingsContributions",
                columns: new[] { "TransferId", "TransferIsStricken" },
                principalTable: "Transactions",
                principalColumns: new[] { "Id", "IsStricken" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SavingsContributions_VisibleTransfer",
                table: "SavingsContributions",
                sql: "NOT \"TransferIsStricken\" ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_SavingsContributions_VisibleTransfer", table: "SavingsContributions");
            migrationBuilder.DropIndex(
                name: "IX_Transactions_Id_IsStricken",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SavingsContributions_VisibleTransfer",
                table: "SavingsContributions");

            migrationBuilder.DropColumn(
                name: "IsStricken",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "TransferIsStricken",
                table: "SavingsContributions");
        }
    }
}
