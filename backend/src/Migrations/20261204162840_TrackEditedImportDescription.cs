using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eora.Api.Migrations
{
    /// <inheritdoc />
    public partial class TrackEditedImportDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EditedSourceDescription",
                table: "IngestionMovementReferences",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EditedSourceDescription",
                table: "IngestionMovementReferences");
        }
    }
}
