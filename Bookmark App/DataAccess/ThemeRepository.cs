using Bookmark_App.CloudSync;
using Bookmark_App.Models;
using Microsoft.Data.Sqlite;

namespace Bookmark_App.DataAccess
{
    public class ThemeRepository : IThemeRepository
    {
        private static string ColumnList =>
            string.Join(", ", ThemeColors.All.Select(info => info.Column));

        /// <summary>
        /// Creates the themes table, adds columns for color groups that are newer than the table,
        /// and writes the built-in themes. Safe to run on every start and after a cloud restore.
        /// </summary>
        public static void EnsureSchema(SqliteConnection connection)
        {
            var columns = string.Join(",\n", ThemeColors.All.Select(info =>
                $"    {info.Column} TEXT NOT NULL DEFAULT '{ThemeColors.ToHex(info.DarkDefault)}'"));

            using (var create = connection.CreateCommand())
            {
                create.CommandText = $@"
CREATE TABLE IF NOT EXISTS themes (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    name       TEXT NOT NULL UNIQUE COLLATE NOCASE,
    is_builtin INTEGER NOT NULL DEFAULT 0,
{columns}
);";
                create.ExecuteNonQuery();
            }

            var existing = GetColumns(connection);
            foreach (var info in ThemeColors.All.Where(info => !existing.Contains(info.Column)))
            {
                using var alter = connection.CreateCommand();
                alter.CommandText =
                    $"ALTER TABLE themes ADD COLUMN {info.Column} TEXT NOT NULL DEFAULT '{ThemeColors.ToHex(info.DarkDefault)}';";
                alter.ExecuteNonQuery();
            }

            // Built-in themes always match the code, so improvements to them reach existing installs.
            foreach (var theme in BuiltInThemes.All)
            {
                RenameClashingCustomTheme(connection, theme.Name);

                using var upsert = connection.CreateCommand();
                var updates = string.Join(", ", ThemeColors.All.Select(info => $"{info.Column} = excluded.{info.Column}"));
                upsert.CommandText = $@"
INSERT INTO themes (name, is_builtin, {ColumnList})
VALUES ($name, 1, {string.Join(", ", ThemeColors.All.Select(info => "$" + info.Column))})
ON CONFLICT(name) DO UPDATE SET is_builtin = 1, {updates};";
                AddParameters(upsert, theme);
                upsert.ExecuteNonQuery();
            }
        }

        public static void EnsureSchema()
        {
            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();
            EnsureSchema(connection);
        }

        public List<Theme> GetAll()
        {
            var result = new List<Theme>();
            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();

            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT id, name, is_builtin, {ColumnList} FROM themes ORDER BY is_builtin DESC, id;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var theme = new Theme
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    IsBuiltIn = reader.GetInt32(2) != 0
                };

                for (var i = 0; i < ThemeColors.All.Count; i++)
                {
                    var info = ThemeColors.All[i];
                    var text = reader.IsDBNull(3 + i) ? null : reader.GetString(3 + i);
                    theme[info.Group] = ThemeColors.TryParseHex(text, out var color) ? color : info.DarkDefault;
                }

                result.Add(theme);
            }

            return result;
        }

        public bool NameExists(string name)
        {
            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM themes WHERE name = $name;";
            cmd.Parameters.AddWithValue("$name", name.Trim());
            return (long)cmd.ExecuteScalar()! > 0;
        }

        public int Insert(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);

            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
INSERT INTO themes (name, is_builtin, {ColumnList})
VALUES ($name, 0, {string.Join(", ", ThemeColors.All.Select(info => "$" + info.Column))});
SELECT last_insert_rowid();";
            AddParameters(cmd, theme);

            var newId = (long)cmd.ExecuteScalar()!;
            MarkDirty();
            return (int)newId;
        }

        public void UpdateColors(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            if (theme.IsBuiltIn)
                throw new InvalidOperationException("Built-in themes cannot be edited.");

            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();
            using var cmd = connection.CreateCommand();
            var assignments = string.Join(", ", ThemeColors.All.Select(info => $"{info.Column} = ${info.Column}"));
            cmd.CommandText = $"UPDATE themes SET {assignments} WHERE id = $id AND is_builtin = 0;";
            foreach (var info in ThemeColors.All)
                cmd.Parameters.AddWithValue("$" + info.Column, ThemeColors.ToHex(theme[info.Group]));
            cmd.Parameters.AddWithValue("$id", theme.Id);
            cmd.ExecuteNonQuery();
            MarkDirty();
        }

        public void Delete(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            if (theme.IsBuiltIn)
                throw new InvalidOperationException("Built-in themes cannot be deleted.");

            using var connection = new SqliteConnection(AppDataConfig.ConnectionString);
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM themes WHERE id = $id AND is_builtin = 0;";
            cmd.Parameters.AddWithValue("$id", theme.Id);
            cmd.ExecuteNonQuery();
            MarkDirty();
        }

        private static void AddParameters(SqliteCommand cmd, Theme theme)
        {
            cmd.Parameters.AddWithValue("$name", theme.Name.Trim());
            foreach (var info in ThemeColors.All)
                cmd.Parameters.AddWithValue("$" + info.Column, ThemeColors.ToHex(theme[info.Group]));
        }

        /// <summary>
        /// A custom theme may already use the name of a newly added built-in theme. Rename it
        /// ("Midnight" becomes "Midnight (custom)") so the built-in does not overwrite it.
        /// </summary>
        private static void RenameClashingCustomTheme(SqliteConnection connection, string builtInName)
        {
            using var find = connection.CreateCommand();
            find.CommandText = "SELECT id FROM themes WHERE name = $name AND is_builtin = 0;";
            find.Parameters.AddWithValue("$name", builtInName);
            if (find.ExecuteScalar() is not long id)
                return;

            var newName = $"{builtInName} (custom)";
            for (var n = 2; NameTaken(connection, newName); n++)
                newName = $"{builtInName} (custom {n})";

            using var rename = connection.CreateCommand();
            rename.CommandText = "UPDATE themes SET name = $newName WHERE id = $id;";
            rename.Parameters.AddWithValue("$newName", newName);
            rename.Parameters.AddWithValue("$id", id);
            rename.ExecuteNonQuery();
        }

        private static bool NameTaken(SqliteConnection connection, string name)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM themes WHERE name = $name;";
            cmd.Parameters.AddWithValue("$name", name);
            return (long)cmd.ExecuteScalar()! > 0;
        }

        private static HashSet<string> GetColumns(SqliteConnection connection)
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA table_info(themes);";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                columns.Add(reader.GetString(1));
            return columns;
        }

        private static void MarkDirty()
        {
            SyncStateManager.Current.IsLocalDirty = true;
            SyncStateManager.Save();
            if (SyncCoordinator.AutoSyncEnabled)
            {
                SyncCoordinator.NotifyDbChanged?.Invoke();
            }
        }
    }
}
