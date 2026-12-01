using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsContributionCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "SavingsContributions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SavingsContributions_CancelledWithoutTransfer",
                table: "SavingsContributions",
                sql: " \"CancelledAt\" IS NULL OR \"TransferId\" IS NULL ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SavingsContributions_CancelledWithoutTransfer",
                table: "SavingsContributions");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "SavingsContributions");
        }
    }
}
