namespace Bookmark_App.Models
{
    /// <summary>
    /// The read-only themes that ship with the app, in the order they appear in the theme list.
    /// They are written to the database on every start, so changing a palette here updates
    /// existing installs. To add one, add a palette below and list it in <see cref="All"/>.
    /// </summary>
    public static class BuiltInThemes
    {
        public static IReadOnlyList<Theme> All =>
        [
            Theme.CreateDark(),
            Theme.CreateLight(),
            Create("True Black", TrueBlack),
            Create("Midnight", Midnight),
            Create("Sakura", Sakura),
        ];

        // Pure black surfaces for OLED screens: black pixels are switched off, so structure
        // comes from outlines and slightly lifted panels instead of gray fills.
        private static readonly Dictionary<ThemeColor, string> TrueBlack = new()
        {
            [ThemeColor.Background] = "#000000",
            [ThemeColor.Sidebar] = "#000000",
            [ThemeColor.Surface] = "#0D0D0D",
            [ThemeColor.Button] = "#1C1C1C",
            [ThemeColor.Control] = "#141414",
            [ThemeColor.Highlight] = "#2A2A2A",
            [ThemeColor.Border] = "#3A3A3A",
            [ThemeColor.Accent] = "#FFFFFF",
            [ThemeColor.Danger] = "#D9443A",
            [ThemeColor.Text] = "#F2F2F2",
            [ThemeColor.SecondaryText] = "#9A9A9A",
            [ThemeColor.PlaceholderText] = "#6B6B6B",
            [ThemeColor.StatusText] = "#FFFFFF",
            [ThemeColor.StatusAll] = "#5B4FC4",
            [ThemeColor.StatusInProgress] = "#1E9E3A",
            [ThemeColor.StatusCompleted] = "#2F3FB0",
            [ThemeColor.StatusOnHold] = "#E89400",
            [ThemeColor.StatusDropped] = "#B3261E",
            [ThemeColor.StatusPlanning] = "#6E6E6E",
        };

        // Deep navy with a cyan accent.
        private static readonly Dictionary<ThemeColor, string> Midnight = new()
        {
            [ThemeColor.Background] = "#0F1626",
            [ThemeColor.Sidebar] = "#0B111E",
            [ThemeColor.Surface] = "#18213A",
            [ThemeColor.Button] = "#24304F",
            [ThemeColor.Control] = "#1E2944",
            [ThemeColor.Highlight] = "#2E3D63",
            [ThemeColor.Border] = "#3E5080",
            [ThemeColor.Accent] = "#5FD4F4",
            [ThemeColor.Danger] = "#E5534B",
            [ThemeColor.Text] = "#E6ECF7",
            [ThemeColor.SecondaryText] = "#9AA8C7",
            [ThemeColor.PlaceholderText] = "#6C7A99",
            [ThemeColor.StatusText] = "#FFFFFF",
            [ThemeColor.StatusAll] = "#6C5CE7",
            [ThemeColor.StatusInProgress] = "#1F9D74",
            [ThemeColor.StatusCompleted] = "#3867D6",
            [ThemeColor.StatusOnHold] = "#E1A23B",
            [ThemeColor.StatusDropped] = "#C0392B",
            [ThemeColor.StatusPlanning] = "#5C6B8A",
        };

        // Soft pink and cream with plum text and accents: a warm light theme.
        private static readonly Dictionary<ThemeColor, string> Sakura = new()
        {
            [ThemeColor.Background] = "#FBF3F5",
            [ThemeColor.Sidebar] = "#F3E1E7",
            [ThemeColor.Surface] = "#FFFFFF",
            [ThemeColor.Button] = "#EBCAD6",
            [ThemeColor.Control] = "#F7E8ED",
            [ThemeColor.Highlight] = "#E9C3D1",
            [ThemeColor.Border] = "#D29CB1",
            [ThemeColor.Accent] = "#8E3B5E",
            [ThemeColor.Danger] = "#D64561",
            [ThemeColor.Text] = "#3B2330",
            [ThemeColor.SecondaryText] = "#7A5566",
            [ThemeColor.PlaceholderText] = "#A88896",
            [ThemeColor.StatusText] = "#FFFFFF",
            [ThemeColor.StatusAll] = "#9B6FC9",
            [ThemeColor.StatusInProgress] = "#4FA37A",
            [ThemeColor.StatusCompleted] = "#5873C9",
            [ThemeColor.StatusOnHold] = "#E39B4C",
            [ThemeColor.StatusDropped] = "#C94C5E",
            [ThemeColor.StatusPlanning] = "#A0919A",
        };

        private static Theme Create(string name, IReadOnlyDictionary<ThemeColor, string> palette)
        {
            var theme = new Theme { Name = name, IsBuiltIn = true };
            foreach (var info in ThemeColors.All)
            {
                theme[info.Group] = palette.TryGetValue(info.Group, out var hex) && ThemeColors.TryParseHex(hex, out var color)
                    ? color
                    : info.DarkDefault;
            }

            return theme;
        }
    }
}
