using Bookmark_App.CloudSync;
using Microsoft.Data.Sqlite;
using System.IO;


namespace Bookmark_App.DataAccess
{
    public static class DatabaseSnapshotService
    {
        /// <summary>
        /// Creates a consistent snapshot of the live DB at AppDataConfig.DatabasePath
        /// and writes it to snapshotPath. Safe to use while the app is running.
        /// </summary>
        /// 
        public static async Task CreateSnapshotAsync(CancellationToken ct = default)
        {
            var snapshotPath = AppDataConfig.SnapshotPath;
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath)!);

            // If you keep failing here due to locks, move snapshot folder to %TEMP% (see below)
            if (File.Exists(snapshotPath))
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                File.Delete(snapshotPath);
            }
                

            await using (var source = new SqliteConnection(AppDataConfig.ConnectionString))
            {
                await source.OpenAsync(ct);

                await using (var cmd = source.CreateCommand())
                {
                    cmd.CommandText = "PRAGMA wal_checkpoint(FULL);";
                    await cmd.ExecuteNonQueryAsync(ct);
                }

                await using (var dest = new SqliteConnection($"Data Source={snapshotPath}"))
                {
                    await dest.OpenAsync(ct);

                    // Reduce extra files
                    await using (var cmd = dest.CreateCommand())
                    {
                        cmd.CommandText = "PRAGMA journal_mode=DELETE;";
                        await cmd.ExecuteNonQueryAsync(ct);
                    }

                    source.BackupDatabase(dest);

                    await dest.CloseAsync();
                }

                await source.CloseAsync();
            }
        }

        internal static void ValidateRestore(SqliteConnection connection)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA integrity_check";
            if (command.ExecuteScalar() as string != "ok")
                throw new InvalidDataException("The backup failed the database integrity check.");
            command.CommandText = "PRAGMA foreign_key_check";
            if (command.ExecuteScalar() != null)
                throw new InvalidDataException("The backup contains broken references.");
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('lists','items','genres','item_genres')";
            if (Convert.ToInt32(command.ExecuteScalar()) != 4)
                throw new InvalidDataException("The backup is missing required tables.");
        }

        /// <summary>
        /// Restores the live DB from a downloaded snapshot file.
        /// Writes into a temp DB first, then swaps atomically.
        /// </summary>
        public static async Task RestoreFromSnapshotAsync(string snapshotPath, CancellationToken ct = default)
        {
            const int attempts = 200;   // ~10s total
            const int delayMs = 50;

            if (string.IsNullOrWhiteSpace(snapshotPath))
                throw new ArgumentException("Snapshot path is required.", nameof(snapshotPath));

            if (!File.Exists(snapshotPath))
                throw new FileNotFoundException("Snapshot file not found.", snapshotPath);

            // Restore into a temp db file first
            var livePath = AppDataConfig.DatabasePath;
            var liveDir = Path.GetDirectoryName(livePath)!;
            Directory.CreateDirectory(liveDir);

            var tempRestoredPath = Path.Combine(
                liveDir,
                $"{Path.GetFileNameWithoutExtension(livePath)}.restoring{Path.GetExtension(livePath)}");

            // If previous restore crashed, clean up
            if (File.Exists(tempRestoredPath))
                File.Delete(tempRestoredPath);

            // Copy snapshot -> tempRestored via BackupDatabase (ensures valid SQLite file)
            await using (var source = new SqliteConnection($"Data Source={snapshotPath}"))
            {
                await source.OpenAsync(ct);

                await using var dest = new SqliteConnection($"Data Source={tempRestoredPath}");
                await dest.OpenAsync(ct);

                source.BackupDatabase(dest);
                DatabaseInitializer.MigrateDatabase(dest);
                ValidateRestore(dest);
            }

            // Backup old live db in case something goes wrong
            var backupOldPath = Path.Combine(
                liveDir,
                $"{Path.GetFileNameWithoutExtension(livePath)}.old{Path.GetExtension(livePath)}");

            // Keep the live database in place until the verified replacement is ready.
            SqliteConnection.ClearAllPools();
            for (int i = 1; ; i++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (File.Exists(livePath))
                        File.Replace(tempRestoredPath, livePath, backupOldPath);
                    else
                        File.Move(tempRestoredPath, livePath);
                    break;
                }
                catch (IOException) when (i < attempts)
                {
                    await Task.Delay(delayMs, ct);
                }
            }

            SyncStateManager.Current.LastLocalChangeUtc = null;
            SyncStateManager.Current.IsLocalDirty = false;
            SyncStateManager.Save();
            // If you want, you can keep .old for recovery, or delete it:
            // File.Delete(backupOldPath);
        }
    }
}