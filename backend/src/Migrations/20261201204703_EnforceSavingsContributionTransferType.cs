using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSavingsContributionTransferType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TransferType",
                table: "SavingsContributions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Transfer");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_Id_Type",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "Id", "Type" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SavingsContributions_TransferType",
                table: "SavingsContributions",
                sql: " \"TransferType\" = 'Transfer' ");

            // Validate existing links before replacing the workspace-only constraint.
            migrationBuilder.AddForeignKey(
                name: "FK_SavingsContributions_Transactions_OwnTransfer",
                table: "SavingsContributions",
                columns: new[] { "WorkspaceId", "TransferId", "TransferType" },
                principalTable: "Transactions",
                principalColumns: new[] { "WorkspaceId", "Id", "Type" },
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.DropForeignKey(
                name: "FK_SavingsContributions_Transactions_WorkspaceId_TransferId",
                table: "SavingsContributions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddForeignKey(
                name: "FK_SavingsContributions_Transactions_WorkspaceId_TransferId",
                table: "SavingsContributions",
                columns: new[] { "WorkspaceId", "TransferId" },
                principalTable: "Transactions",
                principalColumns: new[] { "WorkspaceId", "Id" },
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.DropForeignKey(
                name: "FK_SavingsContributions_Transactions_OwnTransfer",
                table: "SavingsContributions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_Id_Type",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SavingsContributions_TransferType",
                table: "SavingsContributions");

            migrationBuilder.DropColumn(
                name: "TransferType",
                table: "SavingsContributions");
        }
    }
}
