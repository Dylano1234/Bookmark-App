using Bookmark_App.Models;
using System.IO;
using System.Text.Json;

namespace Bookmark_App.Settings;

public static class ThemeStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        AllowDuplicateProperties = false
    };

    public static IReadOnlyList<Theme> LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = BuiltInThemes.All;
            var palettes = defaults.ToDictionary(t => t.Name, t =>
                t.Colors.ToDictionary(pair => pair.Key.ToString(), pair => ThemeColors.ToHex(pair.Value)));
            using var stream = new FileStream(path, FileMode.CreateNew);
            JsonSerializer.Serialize(stream, palettes, Options);
            return defaults;
        }

        var palettesFromFile = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(
            File.ReadAllText(path), Options);
        if (palettesFromFile is not { Count: > 0 })
            throw new JsonException("Include at least one theme.");

        // Supply missing preset colors without rewriting user palettes.
        var presets = BuiltInThemes.All.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var themes = new List<Theme>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = ThemeColors.All.ToDictionary(i => i.Group.ToString(), StringComparer.OrdinalIgnoreCase);
        foreach (var (name, colors) in palettesFromFile)
        {
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name.Trim()) || colors is null)
                throw new JsonException($"Invalid or duplicate theme name '{name}'.");

            var preset = presets.TryGetValue(name.Trim(), out var theme);
            if (theme == null)
                theme = Theme.CreateDark();
            theme.Name = name.Trim();
            System.Windows.Media.Color? legacyText = null;
            foreach (var (key, hex) in colors)
            {
                if (key.Equals("StatusText", StringComparison.OrdinalIgnoreCase) && ThemeColors.TryParseHex(hex, out var shared))
                {
                    // White was generated for every preset before individual label colors existed.
                    if (!preset || shared != System.Windows.Media.Colors.White)
                        legacyText = shared;
                    continue;
                }
                // Older files stored a separate outline before borders matched the field fill.
                if (key.Equals("FieldOutline", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!groups.TryGetValue(key, out var info) || !ThemeColors.TryParseHex(hex, out var color))
                    throw new JsonException($"Invalid color '{key}' in '{name}'. Use a known color name and #RRGGBB.");
                theme[info.Group] = color;
            }

            foreach (var group in ThemeColors.StatusForegrounds)
                if (!colors.Keys.Contains(group.ToString(), StringComparer.OrdinalIgnoreCase))
                    theme[group] = legacyText ?? theme[ThemeColor.Text];

            // Older files may customize the sidebar, text or border without specifying window colors.
            if (!colors.Keys.Contains("TitleBar", StringComparer.OrdinalIgnoreCase))
                theme[ThemeColor.TitleBar] = theme[ThemeColor.Sidebar];
            if (!colors.Keys.Contains("TitleBarText", StringComparer.OrdinalIgnoreCase))
                theme[ThemeColor.TitleBarText] = theme[ThemeColor.Text];
            if (!colors.Keys.Contains("WindowBorder", StringComparer.OrdinalIgnoreCase))
                theme[ThemeColor.WindowBorder] = theme[ThemeColor.Border];
            themes.Add(theme);
        }
        return themes;
    }
}
