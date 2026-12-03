using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class RememberCardOperationReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatchItems_Status",
                table: "ImportBatchItems");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OperationReviewedAt",
                table: "IngestionMovementReferences",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedOperation",
                table: "IngestionMovementReferences",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatchItems_Status",
                table: "ImportBatchItems",
                sql: "\"Status\" IN ('Pending', 'Imported', 'AlreadyImported', 'Provisional', 'NeedsReview', 'PossibleDuplicate', 'Invalid', 'Failed', 'ReviewedOutsideLedger')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatchItems_Status",
                table: "ImportBatchItems");

            migrationBuilder.DropColumn(
                name: "OperationReviewedAt",
                table: "IngestionMovementReferences");

            migrationBuilder.DropColumn(
                name: "ReviewedOperation",
                table: "IngestionMovementReferences");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatchItems_Status",
                table: "ImportBatchItems",
                sql: "\"Status\" IN ('Pending', 'Imported', 'AlreadyImported', 'Provisional', 'NeedsReview', 'PossibleDuplicate', 'Invalid', 'Failed')");
        }
    }
}
