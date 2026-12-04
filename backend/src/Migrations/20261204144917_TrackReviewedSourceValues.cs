using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eora.Api.Migrations
{
    /// <inheritdoc />
    public partial class TrackReviewedSourceValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ReviewedSourceAmount",
                table: "IngestionMovementReferences",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ReviewedSourceDate",
                table: "IngestionMovementReferences",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReviewedSourceAmount",
                table: "IngestionMovementReferences");

            migrationBuilder.DropColumn(
                name: "ReviewedSourceDate",
                table: "IngestionMovementReferences");
        }
    }
}
