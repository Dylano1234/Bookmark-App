using Bookmark_App.DataAccess;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Bookmark_App.Settings
{
    public static class AppSettingsStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static AppSettings Load()
        {
            if (!File.Exists(AppDataConfig.SettingsFilePath))
                return new AppSettings();

            var json = File.ReadAllText(AppDataConfig.SettingsFilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }

        public static void Save(AppSettings settings)
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(AppDataConfig.SettingsFilePath, json, Encoding.UTF8);
        }
    }
}
