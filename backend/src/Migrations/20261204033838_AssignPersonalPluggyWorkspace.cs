using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eora.Api.Migrations
{
    /// <inheritdoc />
    public partial class AssignPersonalPluggyWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PluggyPersonalAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluggyPersonalAssignments", x => x.Id);
                    table.CheckConstraint("CK_PluggyPersonalAssignments_Singleton", "\"Id\" = 1");
                    table.ForeignKey(
                        name: "FK_PluggyPersonalAssignments_PersonalWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "PersonalWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluggyPersonalAssignments_WorkspaceId",
                table: "PluggyPersonalAssignments",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluggyPersonalAssignments");
        }
    }
}
