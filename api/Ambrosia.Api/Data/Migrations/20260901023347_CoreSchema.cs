using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ambrosia.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CoreSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "placeholders");

            migrationBuilder.CreateTable(
                name: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    musicbrainz_id = table.Column<Guid>(type: "uuid", nullable: false),
                    artist = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    primary_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    secondary_types = table.Column<List<string>>(type: "text[]", nullable: false),
                    first_release_date = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    genres = table.Column<List<string>>(type: "text[]", nullable: false),
                    cover_art_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_projects", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: false),
                    highlights = table.Column<string>(type: "text", nullable: false),
                    recommender = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    date_reviewed = table.Column<DateOnly>(type: "date", nullable: false),
                    owns_vinyl = table.Column<bool>(type: "boolean", nullable: false),
                    needs_redux_review = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reviews", x => x.id);
                    table.CheckConstraint("ck_reviews_rating_range", "rating >= 1 AND rating <= 10");
                    table.ForeignKey(
                        name: "FK_reviews_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_projects_musicbrainz_id",
                table: "projects",
                column: "musicbrainz_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reviews_project_id",
                table: "reviews",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_reviews_user_id_project_id",
                table: "reviews",
                columns: new[] { "user_id", "project_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reviews");

            migrationBuilder.DropTable(
                name: "projects");

            migrationBuilder.CreateTable(
                name: "placeholders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_placeholders", x => x.id);
                });
        }
    }
}
