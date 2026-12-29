using Bookmark_App.DataAccess;
using System.IO;
using System.Security;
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

        private static AppSettings? _current;

        /// <summary>
        /// The settings shared by the whole app. Everything that changes a setting changes this
        /// instance, so saving one part never overwrites another with a stale copy.
        /// </summary>
        public static AppSettings Current
        {
            get
            {
                if (_current is null)
                {
                    try
                    {
                        _current = Load();
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException)
                    {
                        LoadError = ex;
                        _current = new AppSettings();
                    }
                }

                return _current;
            }
        }

        /// <summary>Set when loading <see cref="Current"/> failed and defaults are used.</summary>
        public static Exception? LoadError { get; private set; }

        public static AppSettings Load()
        {
            if (!File.Exists(AppDataConfig.SettingsFilePath))
                return new AppSettings();

            var json = File.ReadAllText(AppDataConfig.SettingsFilePath, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            settings.Filters ??= new();
            if (!settings.RememberFilters) settings.Filters.Clear();
            return settings;
        }

        public static void Save(AppSettings settings)
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(AppDataConfig.SettingsFilePath, json, Encoding.UTF8);
        }
    }
}
