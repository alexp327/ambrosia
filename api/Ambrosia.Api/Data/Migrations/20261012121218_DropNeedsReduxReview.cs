using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ambrosia.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DropNeedsReduxReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "needs_redux_review",
                table: "reviews");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "needs_redux_review",
                table: "reviews",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
