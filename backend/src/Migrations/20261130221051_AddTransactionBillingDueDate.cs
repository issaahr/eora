using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionBillingDueDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "BillingDueDate",
                table: "Transactions",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_BillingDueDate",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "BillingDueDate" },
                filter: "\"BillingDueDate\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_BillingDueDate",
                table: "Transactions",
                sql: "\"BillingDueDate\" IS NULL OR (\"AccountId\" IS NOT NULL AND \"Type\" = 'Expense')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_BillingDueDate",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_BillingDueDate",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BillingDueDate",
                table: "Transactions");
        }
    }
}
