using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlyCategoryLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "BillingDueDate",
                table: "Transactions",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoryLimits",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoryLimits", x => new { x.WorkspaceId, x.CategoryId });
                    table.CheckConstraint("CK_CategoryLimits_PositiveAmount", " \"Amount\" > 0 AND \"Amount\" <> 'NaN'::numeric ");
                    table.ForeignKey(
                        name: "FK_CategoryLimits_Categories_WorkspaceId_CategoryId",
                        columns: x => new { x.WorkspaceId, x.CategoryId },
                        principalTable: "Categories",
                        principalColumns: new[] { "WorkspaceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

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
            migrationBuilder.DropTable(
                name: "CategoryLimits");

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
