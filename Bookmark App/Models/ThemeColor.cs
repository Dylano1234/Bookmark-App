using System.Windows.Media;

namespace Bookmark_App.Models
{
    /// <summary>
    /// The color groups of the UI. Every group is one column in the themes table
    /// and one brush resource (<c>Theme.{Group}</c>) that the views bind to.
    /// </summary>
    public enum ThemeColor
    {
        Background,
        Sidebar,
        Surface,
        Button,
        Control,
        Highlight,
        Border,
        Accent,
        Danger,
        Text,
        SecondaryText,
        PlaceholderText,
        StatusText,
        StatusAll,
        StatusInProgress,
        StatusCompleted,
        StatusOnHold,
        StatusDropped,
        StatusPlanning
    }

    public sealed record ThemeColorInfo(
        ThemeColor Group,
        string Column,
        string DisplayName,
        string Category,
        string Description,
        Color DarkDefault,
        Color LightDefault)
    {
        public string ResourceKey => ThemeColors.ResourceKey(Group);
    }

    public static class ThemeColors
    {
        public const string DarkThemeName = "Dark";
        public const string LightThemeName = "Light";

        public static string ResourceKey(ThemeColor group) => $"Theme.{group}";

        public static readonly IReadOnlyList<ThemeColorInfo> All =
        [
            new(ThemeColor.Background, "background", "Background", "Surfaces",
                "Main content area, read-only fields and behind cover images", Hex("#1E1E1E"), Hex("#F3F3F3")),
            new(ThemeColor.Sidebar, "sidebar", "Sidebar", "Surfaces",
                "Navigation bar on the left", Hex("#222222"), Hex("#E4E4E4")),
            new(ThemeColor.Surface, "surface", "Panels", "Surfaces",
                "Page headers, item cards and popups", Hex("#292929"), Hex("#FFFFFF")),

            new(ThemeColor.Button, "button", "Buttons", "Controls",
                "All buttons, including those in popups, and the scrollbar handle", Hex("#333333"), Hex("#D6D6D6")),
            new(ThemeColor.Control, "control", "Fields", "Controls",
                "Text boxes and dropdowns", Hex("#444444"), Hex("#E8E8E8")),
            new(ThemeColor.Highlight, "highlight", "Selection", "Controls",
                "Selected or hovered dropdown item", Hex("#555555"), Hex("#C8C8C8")),
            new(ThemeColor.Border, "border", "Outlines", "Controls",
                "Borders around text boxes, dropdowns, covers and image boxes", Hex("#707070"), Hex("#9A9A9A")),
            new(ThemeColor.Accent, "accent", "Accent", "Controls",
                "Outline of the selected status filter and the rating box", Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.Danger, "danger", "Danger", "Controls",
                "Hover color of delete buttons", Hex("#C84B4B"), Hex("#D64541")),

            new(ThemeColor.Text, "text", "Text", "Text",
                "Titles, labels and button text", Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.SecondaryText, "secondary_text", "Secondary text", "Text",
                "Release schedules, hints and descriptions", Hex("#AAAAAA"), Hex("#5C5C5C")),
            new(ThemeColor.PlaceholderText, "placeholder_text", "Placeholder text", "Text",
                "Empty-field hints such as 'Search by Title'", Hex("#808080"), Hex("#8C8C8C")),
            new(ThemeColor.StatusText, "status_text", "Status text", "Text",
                "Text on the status filter buttons", Hex("#FFFFFF"), Hex("#FFFFFF")),

            new(ThemeColor.StatusAll, "status_all", "All", "Status",
                "Status filter 'All'", Hex("#483D8B"), Hex("#6A5ACD")),
            new(ThemeColor.StatusInProgress, "status_in_progress", "In Progress", "Status",
                "Status filter and card outline", Hex("#008000"), Hex("#2E9B57")),
            new(ThemeColor.StatusCompleted, "status_completed", "Completed", "Status",
                "Status filter and card outline", Hex("#191970"), Hex("#3F51B5")),
            new(ThemeColor.StatusOnHold, "status_on_hold", "On Hold", "Status",
                "Status filter and card outline", Hex("#FFA500"), Hex("#F0A030")),
            new(ThemeColor.StatusDropped, "status_dropped", "Dropped", "Status",
                "Status filter and card outline", Hex("#8B0000"), Hex("#C0392B")),
            new(ThemeColor.StatusPlanning, "status_planning", "Planning", "Status",
                "Status filter and card outline", Hex("#808080"), Hex("#8E8E8E")),
        ];

        public static ThemeColorInfo Get(ThemeColor group) => All[(int)group];

        public static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        public static bool TryParseHex(string? text, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var value = text.Trim().TrimStart('#');
            if (value.Length == 3)
                value = string.Concat(value.Select(c => $"{c}{c}"));
            if (value.Length != 6 || !int.TryParse(value, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
                return false;

            color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }
    }
}
