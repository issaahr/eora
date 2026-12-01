using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class MakeSavingsGoalCreationIdempotent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreationKey",
                table: "SavingsGoals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreationRequestHash",
                table: "SavingsGoals",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavingsGoals_WorkspaceId_CreationKey",
                table: "SavingsGoals",
                columns: new[] { "WorkspaceId", "CreationKey" },
                unique: true,
                filter: " \"CreationKey\" IS NOT NULL ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SavingsGoals_WorkspaceId_CreationKey",
                table: "SavingsGoals");

            migrationBuilder.DropColumn(
                name: "CreationKey",
                table: "SavingsGoals");

            migrationBuilder.DropColumn(
                name: "CreationRequestHash",
                table: "SavingsGoals");
        }
    }
}
