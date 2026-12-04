using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eora.Api.Migrations
{
    /// <inheritdoc />
    public partial class TrackBankDisconnection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DisconnectVersion",
                table: "PluggyConnections",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DisconnectVersion",
                table: "PluggyConnections");
        }
    }
}
