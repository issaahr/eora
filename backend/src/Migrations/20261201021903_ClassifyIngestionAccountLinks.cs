using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class ClassifyIngestionAccountLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "IngestionAccountLinks",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unclassified");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IngestionAccountLinks_Kind",
                table: "IngestionAccountLinks",
                sql: " \"Kind\" IN ('Unclassified', 'BankAccount', 'CreditCard') ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IngestionAccountLinks_Kind",
                table: "IngestionAccountLinks");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "IngestionAccountLinks");
        }
    }
}
