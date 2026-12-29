using Microsoft.Data.Sqlite;
using System.IO;

namespace Bookmark_App.DataAccess
{
    public static class DatabaseInitializer
    {
        public static void Initialize()
        {
            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();

            CreateTables(connection);
            SeedGenres(connection);
            MigrateDatabase(connection);
            RemoveLegacyThemes(connection, Path.Combine(AppDataConfig.AppDataRoot, $"legacy-themes-{Guid.NewGuid():N}.json"));
        }

        internal static void RemoveLegacyThemes(SqliteConnection connection, string backupPath)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'themes'";
            if (command.ExecuteScalar() is null)
                return;

            // Preserve any custom palettes from the old editor before retiring its table.
            command.CommandText = "SELECT * FROM themes WHERE is_builtin = 0";
            var custom = new Dictionary<string, Dictionary<string, string>>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var colors = new Dictionary<string, string>();
                    for (int i = 3; i < reader.FieldCount; i++)
                        colors[reader.GetName(i).Replace("_", "")] = reader.GetString(i);
                    custom.Add((string)reader["name"], colors);
                }
            }

            if (custom.Count > 0)
            {
                using var stream = new FileStream(backupPath, FileMode.CreateNew);
                System.Text.Json.JsonSerializer.Serialize(stream, custom, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            }

            command.CommandText = "DROP TABLE themes";
            command.ExecuteNonQuery();
        }

        private static void CreateTables(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS lists (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    title       TEXT NOT NULL,
    cover_image BLOB,
    display_names TEXT
);

CREATE TABLE IF NOT EXISTS items (
    id               INTEGER PRIMARY KEY AUTOINCREMENT,
    list_id          INTEGER NOT NULL,
    title            TEXT NOT NULL,
    status           INTEGER NOT NULL,          -- enum ItemStatus
    progress_current DECIMAL(5,1) NOT NULL DEFAULT 0.0,
    progress_max     DECIMAL(5,1),
    rating           DECIMAL(3,1),
    url              TEXT,
    cover_image      BLOB,
    release_schedule TEXT,
    increment_amount DECIMAL(2,1) NOT NULL DEFAULT 1.0,
    increment_limit  DECIMAL(2,1) NOT NULL DEFAULT 0.0,
    FOREIGN KEY (list_id) REFERENCES lists(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS genres (
    id   INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS item_genres (
    item_id  INTEGER NOT NULL,
    genre_id INTEGER NOT NULL,
    PRIMARY KEY (item_id, genre_id),
    FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    FOREIGN KEY (genre_id) REFERENCES genres(id) ON DELETE CASCADE
);
";
            cmd.ExecuteNonQuery();
        }

        private static void SeedGenres(SqliteConnection connection)
        {
            string[] defaultGenres =
            {
                "Action", "Adventure", "Comedy", "Drama", "Fantasy",
                "Sci-Fi", "Slice of Life", "Romance", "Horror",
                "Mystery", "Thriller", "Sports", "Isekai", "Adult",
                "Martial Arts", "Supernatural", "Historical", "Mecha", "Music",
                "Reincarnation", "School", "Superhuman", "Psychological", 
                "Regression", "Time Travel", "System", "Dungeon",
                "Seinen", "Shounen", "Shoujo", "Josei", "Villainess"
            };

            using var insertCmd = connection.CreateCommand();
            insertCmd.CommandText = "INSERT OR IGNORE INTO genres (name) VALUES ($name);";
            var nameParam = insertCmd.CreateParameter();
            nameParam.ParameterName = "$name";
            insertCmd.Parameters.Add(nameParam);

            foreach (var g in defaultGenres)
            {
                nameParam.Value = g;
                insertCmd.ExecuteNonQuery();
            }
        }

        private static bool ColumnExists(SqliteConnection connection, string table, string column)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info({table});";

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                if (reader.GetString(1)
                    .Equals(column, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static void MigrateDatabase(SqliteConnection connection)
        {
            if (!ColumnExists(connection, "lists", "display_names"))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "ALTER TABLE lists ADD COLUMN display_names TEXT;";
                cmd.ExecuteNonQuery();
            }

            if (!ColumnExists(connection, "items", "release_schedule"))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText =
                    "ALTER TABLE items ADD COLUMN release_schedule TEXT;";
                cmd.ExecuteNonQuery();
            }

            if (!ColumnExists(connection, "items", "increment_amount"))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText =
                    """
            ALTER TABLE items
            ADD COLUMN increment_amount DECIMAL(2,1)
            NOT NULL DEFAULT 1.0;
            """;
                cmd.ExecuteNonQuery();
            }

            if (!ColumnExists(connection, "items", "increment_limit"))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText =
                    """
            ALTER TABLE items
            ADD COLUMN increment_limit DECIMAL(2,1)
            NOT NULL DEFAULT 0.0;
            """;
                cmd.ExecuteNonQuery();
            }
        }
    }
}
