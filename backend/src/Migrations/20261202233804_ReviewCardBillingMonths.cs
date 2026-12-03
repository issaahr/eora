using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class ReviewCardBillingMonths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillingForecastEvidence",
                table: "Transactions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BillingForecastMonth",
                table: "Transactions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BillingForecastRuleVersion",
                table: "Transactions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ReviewedBillingMonth",
                table: "Transactions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ReviewedBillingMonth",
                table: "ImportBatchItems",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CardMonthDecisions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionId = table.Column<int>(type: "integer", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemNumber = table.Column<int>(type: "integer", nullable: true),
                    PreviousMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestedMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestionEvidence = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SuggestionRuleVersion = table.Column<int>(type: "integer", nullable: true),
                    SelectedMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardMonthDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CardMonthDecisions_PersonalWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "PersonalWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_BillingForecastMonth",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "BillingForecastMonth" },
                filter: "\"BillingForecastMonth\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WorkspaceId_ReviewedBillingMonth",
                table: "Transactions",
                columns: new[] { "WorkspaceId", "ReviewedBillingMonth" },
                filter: "\"ReviewedBillingMonth\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_BillingMonths",
                table: "Transactions",
                sql: "(\"ReviewedBillingMonth\" IS NULL OR EXTRACT(DAY FROM \"ReviewedBillingMonth\") = 1) AND (\"BillingForecastMonth\" IS NULL OR EXTRACT(DAY FROM \"BillingForecastMonth\") = 1) AND ((\"ReviewedBillingMonth\" IS NULL AND \"BillingForecastMonth\" IS NULL) OR (\"AccountId\" IS NOT NULL AND \"Type\" = 'Expense'))");

            migrationBuilder.CreateIndex(
                name: "IX_CardMonthDecisions_WorkspaceId_TransactionId_Id",
                table: "CardMonthDecisions",
                columns: new[] { "WorkspaceId", "TransactionId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CardMonthDecisions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_BillingForecastMonth",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WorkspaceId_ReviewedBillingMonth",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_BillingMonths",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BillingForecastEvidence",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BillingForecastMonth",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BillingForecastRuleVersion",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "ReviewedBillingMonth",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "ReviewedBillingMonth",
                table: "ImportBatchItems");
        }
    }
}
