using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HouseholdExpenseManager.Api.Migrations
{
    /// <inheritdoc />
    public partial class DeduplicatePluggyNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PluggyEventReceipts",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluggyEventReceipts", x => new { x.ItemId, x.EventId });
                    table.ForeignKey(
                        name: "FK_PluggyEventReceipts_PluggyConnections_ItemId",
                        column: x => x.ItemId,
                        principalTable: "PluggyConnections",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluggyEventReceipts_ReceivedAt",
                table: "PluggyEventReceipts",
                column: "ReceivedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluggyEventReceipts");
        }
    }
}
