namespace Bookmark_App.Settings
{
    public sealed class AppSettings
    {
        public WindowSettings MainWindow { get; set; } = new();

        /// <summary>
        /// Name of the applied theme. Local to this device, never synced; null means the Dark theme.
        /// </summary>
        public string? SelectedTheme { get; set; }
        public bool ShowListWatermark { get; set; } = true;
        public bool ShowStatusCounts { get; set; } = true;
        public bool SmoothScrolling { get; set; } = true;
        public int InterfaceScale { get; set; } = 100;
        public int ItemsPerPage { get; set; } = 20;
        public string DefaultSort { get; set; } = "Status";
        public bool RememberFilters { get; set; }
        public bool RememberLastList { get; set; }
        public int? LastListId { get; set; }
        public Dictionary<int, ListFilters> Filters { get; set; } = new();
        public string? DismissedRelease { get; set; }
        public bool IsSidebarCollapsed { get; set; }
        public bool ShowStatusGradient { get; set; } = true;
    }

    public record ListFilters(Models.ItemStatus Status, int GenreId, string? Search, string? Sort);

    public sealed class WindowSettings
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsMaximized { get; set; }
    }
}
