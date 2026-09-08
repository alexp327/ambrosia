using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Npgsql;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Puts a Project in the database with SQL. This spec has no HTTP path that
/// creates one — a MusicBrainz identifier is mandatory (ADR-0001) and the
/// catalogue arrives with the next spec — so a Project is a fact about the
/// database a test sets up, not behaviour it drives. Reviews are still only
/// ever written over HTTP. ADR-0005.
/// </summary>
public static class ProjectSeed
{
    public static async Task InsertAsync(string connectionString, Project project)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO projects
                (id, musicbrainz_id, artist, title, primary_type,
                 secondary_types, first_release_date, genres, cover_art_url)
            VALUES (@id, @musicbrainz_id, @artist, @title, @primary_type,
                    @secondary_types, @first_release_date, @genres, @cover_art_url)
            """,
            connection);
        command.Parameters.AddWithValue("id", project.Id);
        command.Parameters.AddWithValue("musicbrainz_id", project.MusicBrainzId);
        command.Parameters.AddWithValue("artist", project.Artist);
        command.Parameters.AddWithValue("title", project.Title);
        command.Parameters.AddWithValue("primary_type", (object?)project.PrimaryType ?? DBNull.Value);
        command.Parameters.AddWithValue("secondary_types", project.SecondaryTypes);
        command.Parameters.AddWithValue("first_release_date", (object?)project.FirstReleaseDate ?? DBNull.Value);
        command.Parameters.AddWithValue("genres", project.Genres);
        command.Parameters.AddWithValue("cover_art_url", (object?)project.CoverArtUrl ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
}
