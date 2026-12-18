using System.Windows.Media;

namespace Bookmark_App.Models
{
    public sealed class Theme
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsBuiltIn { get; set; }
        public Dictionary<ThemeColor, Color> Colors { get; } = new();

        public Color this[ThemeColor group]
        {
            get => Colors.TryGetValue(group, out var color) ? color : ThemeColors.Get(group).DarkDefault;
            set => Colors[group] = value;
        }

        public static Theme CreateDark()
        {
            var theme = new Theme { Name = ThemeColors.DarkThemeName, IsBuiltIn = true };
            foreach (var info in ThemeColors.All)
                theme[info.Group] = info.DarkDefault;
            return theme;
        }

        public static Theme CreateLight()
        {
            var theme = new Theme { Name = ThemeColors.LightThemeName, IsBuiltIn = true };
            foreach (var info in ThemeColors.All)
                theme[info.Group] = info.LightDefault;
            return theme;
        }

        public override string ToString() => Name;
    }
}
