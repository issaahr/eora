using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsContributions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SavingsContributions",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoalId = table.Column<int>(type: "integer", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TransferId = table.Column<int>(type: "integer", nullable: true),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsContributions", x => new { x.WorkspaceId, x.GoalId, x.Id });
                    table.CheckConstraint("CK_SavingsContributions_PositiveAmount", " \"Amount\" > 0 AND \"Amount\" <> 'NaN'::numeric ");
                    table.ForeignKey(
                        name: "FK_SavingsContributions_SavingsGoals_WorkspaceId_GoalId",
                        columns: x => new { x.WorkspaceId, x.GoalId },
                        principalTable: "SavingsGoals",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SavingsContributions_Transactions_TransferId",
                        column: x => x.TransferId,
                        principalTable: "Transactions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavingsContributions_TransferId",
                table: "SavingsContributions",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsContributions_WorkspaceId_TransferId",
                table: "SavingsContributions",
                columns: new[] { "WorkspaceId", "TransferId" },
                unique: true,
                filter: " \"TransferId\" IS NOT NULL ");

            // Keep the nullable workspace of legacy ledger entries outside EF's alternate keys.
            migrationBuilder.AddForeignKey(
                name: "FK_SavingsContributions_Transactions_WorkspaceId_TransferId",
                table: "SavingsContributions",
                columns: new[] { "WorkspaceId", "TransferId" },
                principalTable: "Transactions",
                principalColumns: new[] { "WorkspaceId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavingsContributions");
        }
    }
}
