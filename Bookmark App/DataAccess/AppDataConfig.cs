using System.IO;

namespace Bookmark_App.DataAccess
{
    public static class AppDataConfig
    {
        public static readonly string AppDataRoot =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BookmarkApp");

        public static string ThemesFilePath => Path.Combine(AppDataRoot, "themes.json");

        public static string SettingsFilePath
        {
            get
            {
                Directory.CreateDirectory(AppDataRoot);
                return Path.Combine(AppDataRoot, "appsettings.json");
            }
        }

        public static string DatabasePath
        {
            get
            {
                Directory.CreateDirectory(AppDataRoot);
                return Path.Combine(AppDataRoot, "bookmark.db");
            }
        }

        public static string ConnectionString => $"Data Source={DatabasePath}";

        public static string ScrapingConfigDirectory
        {
            get
            {
                var path = Path.Combine(AppDataRoot, "scrapingconfigs");
                Directory.CreateDirectory(path);
                return path;
            }
        }

        public static string SnapshotDirectory
        {
            get
            {
                var path = Path.Combine(AppDataRoot, "snapshot");
                Directory.CreateDirectory(path);
                return path;
            }
        }

        public static string SnapshotPath =>
            Path.Combine(SnapshotDirectory, "bookmark.snapshot.db");

        public static string ManifestFilePath =>
            Path.Combine(SnapshotDirectory, "bookmark.manifest.json");

        public static string CloudIncomingDirectory
        {
            get
            {
                var path = Path.Combine(AppDataRoot, "cloud-incoming");
                Directory.CreateDirectory(path);
                return path;
            }
        }

        public static string IncomingSnapshotFilePath =>
            Path.Combine(CloudIncomingDirectory, "bookmark.snapshot.db");

        public static string IncomingManifestFilePath =>
            Path.Combine(CloudIncomingDirectory, "bookmark.manifest.json");
    }
}
