using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ambrosia.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clerk_user_id = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_clerk_user_id",
                table: "users",
                column: "clerk_user_id",
                unique: true);

            // Every Guid already stamped on a Review or Backlog Entry becomes a
            // User, keeping that Guid and unclaimed, before the foreign keys can
            // refuse them. No Review or Backlog Entry is rewritten. ADR-0014.
            migrationBuilder.Sql(
                """
                INSERT INTO users (id, clerk_user_id, created_at)
                SELECT user_id, NULL, now()
                FROM (SELECT user_id FROM reviews UNION SELECT user_id FROM backlog_entries) AS owners;
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_backlog_entries_users_user_id",
                table: "backlog_entries",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reviews_users_user_id",
                table: "reviews",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_backlog_entries_users_user_id",
                table: "backlog_entries");

            migrationBuilder.DropForeignKey(
                name: "FK_reviews_users_user_id",
                table: "reviews");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
