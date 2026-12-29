using System.Windows.Media;

namespace Bookmark_App.Models
{
    /// <summary>
    /// Each group maps to one dynamic brush resource.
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
        StatusAllText,
        StatusInProgressText,
        StatusCompletedText,
        StatusOnHoldText,
        StatusDroppedText,
        StatusPlanningText,
        StatusAll,
        StatusInProgress,
        StatusCompleted,
        StatusOnHold,
        StatusDropped,
        StatusPlanning,
        LogoFill,
        LogoOutline,
        PlaceholderBackground,
        PlaceholderFill,
        PlaceholderOutline,
        EditField,
        DetailField,
        TitleBar,
        TitleBarText,
        WindowBorder
    }

    public sealed record ThemeColorInfo(
        ThemeColor Group,
        Color DarkDefault,
        Color LightDefault)
    {
        public string ResourceKey => ThemeColors.ResourceKey(Group);
    }

    public static class ThemeColors
    {
        internal static readonly ThemeColor[] StatusForegrounds =
        [
            ThemeColor.StatusAllText,
            ThemeColor.StatusInProgressText,
            ThemeColor.StatusCompletedText,
            ThemeColor.StatusOnHoldText,
            ThemeColor.StatusDroppedText,
            ThemeColor.StatusPlanningText,
        ];
        public const string DarkThemeName = "Dark";
        public const string LightThemeName = "Light";

        public static string ResourceKey(ThemeColor group) => $"Theme.{group}";

        public static readonly IReadOnlyList<ThemeColorInfo> All =
        [
            new(ThemeColor.Background, Hex("#1E1E1E"), Hex("#F3F3F3")),
            new(ThemeColor.Sidebar, Hex("#171717"), Hex("#E4E4E4")),
            new(ThemeColor.Surface, Hex("#292929"), Hex("#FFFFFF")),

            new(ThemeColor.Button, Hex("#333333"), Hex("#D6D6D6")),
            new(ThemeColor.Control, Hex("#2E2E2E"), Hex("#E8E8E8")),
            new(ThemeColor.Highlight, Hex("#404040"), Hex("#C8C8C8")),
            new(ThemeColor.Border, Hex("#707070"), Hex("#9A9A9A")),
            new(ThemeColor.Accent, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.Danger, Hex("#C84B4B"), Hex("#D64541")),

            new(ThemeColor.Text, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.SecondaryText, Hex("#AAAAAA"), Hex("#5C5C5C")),
            new(ThemeColor.PlaceholderText, Hex("#808080"), Hex("#8C8C8C")),
            new(ThemeColor.StatusAllText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.StatusInProgressText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.StatusCompletedText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.StatusOnHoldText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.StatusDroppedText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.StatusPlanningText, Hex("#FFFFFF"), Hex("#1E1E1E")),

            new(ThemeColor.StatusAll, Hex("#5B4FC4"), Hex("#6A5ACD")),
            new(ThemeColor.StatusInProgress, Hex("#1E9E3A"), Hex("#2E9B57")),
            new(ThemeColor.StatusCompleted, Hex("#2F3FB0"), Hex("#3F51B5")),
            new(ThemeColor.StatusOnHold, Hex("#E89400"), Hex("#F0A030")),
            new(ThemeColor.StatusDropped, Hex("#B3261E"), Hex("#C0392B")),
            new(ThemeColor.StatusPlanning, Hex("#6E6E6E"), Hex("#8E8E8E")),

            new(ThemeColor.LogoFill, Hex("#F23C38"), Hex("#D64541")),
            new(ThemeColor.LogoOutline, Hex("#A62020"), Hex("#912D2B")),
            new(ThemeColor.PlaceholderBackground, Hex("#292929"), Hex("#E8E8E8")),
            new(ThemeColor.PlaceholderFill, Hex("#4C4C4C"), Hex("#C0C0C0")),
            new(ThemeColor.PlaceholderOutline, Hex("#707070"), Hex("#858585")),

            new(ThemeColor.EditField, Hex("#333333"), Hex("#D6D6D6")),
            new(ThemeColor.DetailField, Hex("#404040"), Hex("#E6E6E6")),

            new(ThemeColor.TitleBar, Hex("#171717"), Hex("#E4E4E4")),
            new(ThemeColor.TitleBarText, Hex("#FFFFFF"), Hex("#1E1E1E")),
            new(ThemeColor.WindowBorder, Hex("#707070"), Hex("#9A9A9A")),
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
