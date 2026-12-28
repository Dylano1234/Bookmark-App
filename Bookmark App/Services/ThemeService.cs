using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Settings;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace Bookmark_App.Services;

public static class ThemeService
{
    public static IReadOnlyList<Theme> Themes { get; private set; } = [];
    public static Theme Current { get; private set; } = Theme.CreateDark();

    public static event Action<Theme>? ThemeApplied;

    public static void Initialize()
    {
        try
        {
            Themes = ThemeStore.LoadOrCreate(AppDataConfig.ThemesFilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException)
        {
            Themes = BuiltInThemes.All;
            MessageBox.Show($"Using the default themes because {AppDataConfig.ThemesFilePath} could not be loaded.\n\n{ex.Message}",
                "Settings warning", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        var saved = AppSettingsStore.Current.SelectedTheme;
        Apply(Themes.FirstOrDefault(t => t.Name.Equals(saved, StringComparison.OrdinalIgnoreCase))
            ?? Themes.FirstOrDefault(t => t.Name.Equals(ThemeColors.DarkThemeName, StringComparison.OrdinalIgnoreCase))
            ?? Themes[0]);
    }

    public static void Apply(Theme theme)
    {
        foreach (var info in ThemeColors.All)
        {
            var brush = new SolidColorBrush(theme[info.Group]);
            brush.Freeze();
            Application.Current.Resources[info.ResourceKey] = brush;
        }
        var resources = Application.Current.Resources;
        resources["Theme.DropdownHover"] = ButtonInteractionBehavior.GetInteractionBrush(
            (Brush)resources["Theme.EditField"], isPressed: false);
        Current = theme;
        ThemeApplied?.Invoke(theme);
    }
}
