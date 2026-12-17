using Bookmark_App.DataAccess;
using Bookmark_App.Settings;
using Bookmark_App.ViewModels;
using System.ComponentModel;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Windows;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool _allowClose = false;
        private readonly AppSettings _settings;

        public MainWindow()
        {
            _settings = LoadSettings();
            InitializeComponent();
            DataContext = new MainViewModel();
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
            SourceInitialized += OnSourceInitialized;
            SizeChanged += MainWindow_SizeChanged;
        }

        private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateMinimumWidth(e.NewSize.Height);
        }

        private void UpdateMinimumWidth(double height)
        {
            if (!double.IsFinite(height) ||
                !double.IsFinite(MinHeight) ||
                !double.IsFinite(MaxHeight))
            {
                return;
            }

            MinWidth = GetMinimumWidth(height, MinHeight, MaxHeight);
        }

        private static double GetMinimumWidth(double height, double minimumHeight, double maximumHeight)
        {
            if (!double.IsFinite(height) ||
                !double.IsFinite(minimumHeight) ||
                !double.IsFinite(maximumHeight))
            {
                return 0;
            }

            var heightRange = maximumHeight - minimumHeight;
            var progress = heightRange > 0
                ? Math.Clamp((height - minimumHeight) / heightRange, 0, 1)
                : 0;
            var minimumWidthAtMinimumHeight = minimumHeight * (16.0 / 9.0);
            var minimumWidthAtMaximumHeight = maximumHeight * (3.0 / 4.0);
            return minimumWidthAtMinimumHeight +
                   (minimumWidthAtMaximumHeight - minimumWidthAtMinimumHeight) * progress;
        }

        private void LayoutRoot_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SidebarColumn.Width = new GridLength(e.NewSize.Height * (380.0 / 1009.0));
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;

            if (DataContext is MainViewModel vm)
                await vm.InitializeCommand.ExecuteAsync(null);
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_allowClose)
                return;

            e.Cancel = true; // prevent immediate shutdown



            if (DataContext is MainViewModel vm)
            {
                if (vm.OpenExitSyncViewCommand.CanExecute(null))
                    vm.OpenExitSyncViewCommand.Execute(null);

                // Start the exit-sync process(VM will call back when done)
                vm.BeginExitSync();
            }
        }

        // Call this from VM when sync is finished:
        public void AllowCloseAndShutdown()
        {
            SaveSettings();
            _allowClose = true;
            Application.Current.Shutdown();
        }

        private static AppSettings LoadSettings()
        {
            try
            {
                return AppSettingsStore.Load();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException)
            {
                MessageBox.Show(
                    $"Window settings could not be loaded. Default settings will be used.\n\n{ex.Message}",
                    "Settings warning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return new AppSettings();
            }
        }

        private void SaveSettings()
        {
            var bounds = WindowState == WindowState.Maximized
                ? RestoreBounds
                : new Rect(Left, Top, ActualWidth, ActualHeight);

            _settings.MainWindow = new WindowSettings
            {
                Left = bounds.Left,
                Top = bounds.Top,
                Width = bounds.Width,
                Height = bounds.Height,
                IsMaximized = WindowState == WindowState.Maximized
            };

            try
            {
                AppSettingsStore.Save(_settings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                MessageBox.Show(
                    $"Window settings could not be saved.\n\n{ex.Message}",
                    "Settings warning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void OnSourceInitialized(object sender, System.EventArgs e)
        {
            var defaultWorkArea = SystemParameters.WorkArea;
            MinHeight = defaultWorkArea.Height * 0.36;
            MaxHeight = SystemParameters.PrimaryScreenHeight;

            var savedWindow = _settings.MainWindow;
            if (savedWindow is not null &&
                double.IsFinite(savedWindow.Left) &&
                double.IsFinite(savedWindow.Top) &&
                double.IsFinite(savedWindow.Width) &&
                double.IsFinite(savedWindow.Height) &&
                savedWindow.Height >= MinHeight &&
                savedWindow.Width >= GetMinimumWidth(savedWindow.Height, MinHeight, MaxHeight))
            {
                UpdateMinimumWidth(savedWindow.Height);
                Width = Math.Min(savedWindow.Width, SystemParameters.VirtualScreenWidth);
                Height = Math.Min(savedWindow.Height, SystemParameters.VirtualScreenHeight);
                Left = savedWindow.Left;
                Top = savedWindow.Top;

                if (!IsVisibleOnCurrentScreens(Left, Top, Width, Height))
                {
                    var workArea = SystemParameters.WorkArea;
                    Left = workArea.Left + (workArea.Width - Width) / 2;
                    Top = workArea.Top + (workArea.Height - Height) / 2;
                }

                WindowState = savedWindow.IsMaximized ? WindowState.Maximized : WindowState.Normal;
                return;
            }

            Height = defaultWorkArea.Height * 0.7;
            UpdateMinimumWidth(Height);
            Width = Height * (16.0 / 9.0);
        }

        private static bool IsVisibleOnCurrentScreens(double left, double top, double width, double height)
        {
            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualTop = SystemParameters.VirtualScreenTop;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

            var visibleWidth = Math.Min(left + width, virtualRight) - Math.Max(left, virtualLeft);
            var visibleHeight = Math.Min(top + height, virtualBottom) - Math.Max(top, virtualTop);
            return visibleWidth >= 100 && visibleHeight >= 40;
        }
    }
}
