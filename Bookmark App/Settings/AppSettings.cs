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
        public bool IsSidebarCollapsed { get; set; }
        public bool ShowStatusGradient { get; set; } = true;
    }

    public sealed class WindowSettings
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsMaximized { get; set; }
    }
}
