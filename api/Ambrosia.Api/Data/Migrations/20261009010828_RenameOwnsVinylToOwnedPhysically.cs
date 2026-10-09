using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ambrosia.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameOwnsVinylToOwnedPhysically : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "owns_vinyl",
                table: "reviews",
                newName: "owned_physically");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "owned_physically",
                table: "reviews",
                newName: "owns_vinyl");
        }
    }
}
