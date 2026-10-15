using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ambrosia.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBacklogDateRecommended : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "date_recommended",
                table: "backlog_entries",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "date_recommended",
                table: "backlog_entries");
        }
    }
}
