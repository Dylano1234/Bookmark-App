using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Settings;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;

namespace Bookmark_App.Services
{
    /// <summary>
    /// Loads themes, applies one by swapping the <c>Theme.*</c> brushes in the application resources,
    /// and remembers the applied theme in appsettings.json (local to this device).
    /// </summary>
    public static class ThemeService
    {
        private static readonly IThemeRepository Repository = new ThemeRepository();

        public static Theme Current { get; private set; } = Theme.CreateDark();

        /// <summary>Raised when the list of themes or the applied theme changes.</summary>
        public static event Action? ThemesChanged;

        public static List<Theme> GetAll()
        {
            try
            {
                return Repository.GetAll();
            }
            catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or IOException)
            {
                return BuiltInThemes.All.ToList();
            }
        }

        /// <summary>Applies the theme saved in appsettings, or Dark when there is none.</summary>
        public static void Initialize()
        {
            var themes = GetAll();
            var selected = Find(themes, AppSettingsStore.Current.SelectedTheme) ?? Find(themes, ThemeColors.DarkThemeName) ?? Theme.CreateDark();
            Apply(selected, save: false);
        }

        public static void Apply(Theme theme, bool save = true)
        {
            ArgumentNullException.ThrowIfNull(theme);
            WriteBrushes(Application.Current.Resources, theme.Colors);
            Current = theme;

            if (save)
            {
                AppSettingsStore.Current.SelectedTheme = theme.Name;
                try
                {
                    AppSettingsStore.Save(AppSettingsStore.Current);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                    MessageBox.Show(
                        $"The selected theme could not be saved and will reset on the next start.\n\n{ex.Message}",
                        "Settings warning",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            ThemesChanged?.Invoke();
        }

        public static Theme Create(string name, IReadOnlyDictionary<ThemeColor, Color> colors)
        {
            var theme = new Theme { Name = name.Trim() };
            foreach (var (group, color) in colors)
                theme[group] = color;

            theme.Id = Repository.Insert(theme);
            ThemesChanged?.Invoke();
            return theme;
        }

        /// <summary>
        /// Saves edited colors. Does not re-apply: changes to the applied theme reach the app
        /// when the user presses Apply (or on the next start).
        /// </summary>
        public static void SaveColors(Theme theme)
        {
            Repository.UpdateColors(theme);
        }

        public static void Delete(Theme theme)
        {
            Repository.Delete(theme);
            if (string.Equals(theme.Name, Current.Name, StringComparison.OrdinalIgnoreCase))
            {
                Apply(Find(GetAll(), ThemeColors.DarkThemeName) ?? Theme.CreateDark());
                return;
            }

            ThemesChanged?.Invoke();
        }

        public static ValidationResult ValidateName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return ValidationResult.Failure("Give the theme a name.");
            if (name.Trim().Length > 40)
                return ValidationResult.Failure("Use at most 40 characters.");
            if (Repository.NameExists(name))
                return ValidationResult.Failure("A theme with this name already exists.");
            return ValidationResult.Success();
        }

        /// <summary>
        /// Call after the database was replaced by a cloud download: the downloaded database may
        /// predate the themes table, or no longer contain the applied theme.
        /// </summary>
        public static void ReloadAfterRestore()
        {
            ThemeRepository.EnsureSchema();
            var themes = GetAll();
            var selected = Find(themes, Current.Name);
            if (selected is null)
            {
                Apply(Find(themes, ThemeColors.DarkThemeName) ?? Theme.CreateDark());
                return;
            }

            Apply(selected, save: false);
        }

        /// <summary>Writes one brush per color group into a resource dictionary.</summary>
        public static void WriteBrushes(ResourceDictionary resources, IReadOnlyDictionary<ThemeColor, Color> colors)
        {
            foreach (var info in ThemeColors.All)
            {
                var color = colors.TryGetValue(info.Group, out var c) ? c : info.DarkDefault;
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                resources[info.ResourceKey] = brush;
            }
        }

        private static Theme? Find(IEnumerable<Theme> themes, string? name) =>
            name is null ? null : themes.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}
