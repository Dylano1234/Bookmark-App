using System.Windows.Media;

namespace Bookmark_App.Models
{
    public sealed class Theme
    {
        public string Name { get; set; } = string.Empty;
        public Dictionary<ThemeColor, Color> Colors { get; } = new();

        public Color this[ThemeColor group]
        {
            get => Colors.TryGetValue(group, out var color) ? color : ThemeColors.Get(group).DarkDefault;
            set => Colors[group] = value;
        }

        public static Theme CreateDark()
        {
            var theme = new Theme { Name = ThemeColors.DarkThemeName };
            foreach (var info in ThemeColors.All)
                theme[info.Group] = info.DarkDefault;
            return theme;
        }

        public static Theme CreateLight()
        {
            var theme = new Theme { Name = ThemeColors.LightThemeName };
            foreach (var info in ThemeColors.All)
                theme[info.Group] = info.LightDefault;
            return theme;
        }

        public override string ToString() => Name;
    }
}
