using Bookmark_App.CloudSync;
using Bookmark_App.Services;
﻿using Bookmark_App.DataAccess;
using Bookmark_App.Settings;
using Bookmark_App.ViewModels;
using System.ComponentModel;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const int WmSizing = 0x0214;
        private const int WmWindowPosChanging = 0x0046;
        private const int WmszLeft = 1;
        private const int WmszTopLeft = 4;
        private const int WmszBottomLeft = 7;
        private const uint SwpNoSize = 0x0001;

        private bool _closing;
        private bool _allowClose = false;
        private readonly AppSettings _settings;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeWindowPos
        {
            public IntPtr Hwnd;
            public IntPtr HwndInsertAfter;
            public int X;
            public int Y;
            public int Cx;
            public int Cy;
            public uint Flags;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

        public MainWindow()
        {
            _settings = LoadSettings();
            InitializeComponent();
            InitializeEditorNavigation();
            Title = $"Bookmark App {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
            DataContext = new MainViewModel();
            CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack, (_, _) => Browse(false)));
            CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseForward, (_, _) => Browse(true)));
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
            SourceInitialized += OnSourceInitialized;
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

        private IntPtr MainWindowHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == WmWindowPosChanging && lParam != IntPtr.Zero &&
                PresentationSource.FromVisual(this) is HwndSource source)
            {
                EnforceMinimumWidthForWindowPos(hwnd, lParam, source);
                return IntPtr.Zero;
            }

            if (message != WmSizing || lParam == IntPtr.Zero ||
                PresentationSource.FromVisual(this) is not HwndSource sizingSource ||
                !GetWindowRect(hwnd, out var windowRect) ||
                !GetClientRect(hwnd, out var clientRect))
            {
                return IntPtr.Zero;
            }

            var proposedRect = Marshal.PtrToStructure<NativeRect>(lParam);
            var nonClientWidth = windowRect.Right - windowRect.Left - (clientRect.Right - clientRect.Left);
            var nonClientHeight = windowRect.Bottom - windowRect.Top - (clientRect.Bottom - clientRect.Top);
            var scale = sizingSource.CompositionTarget.TransformToDevice;
            var proposedHeight = (proposedRect.Bottom - proposedRect.Top - nonClientHeight) / scale.M22;
            var minimumWidth = GetMinimumWidth(proposedHeight, MinHeight, MaxHeight);
            var minimumOuterWidth = (int)Math.Ceiling(minimumWidth * scale.M11 + nonClientWidth);

            if (proposedRect.Right - proposedRect.Left < minimumOuterWidth)
            {
                if (wParam.ToInt32() is WmszLeft or WmszTopLeft or WmszBottomLeft)
                {
                    proposedRect.Left = proposedRect.Right - minimumOuterWidth;
                }
                else
                {
                    proposedRect.Right = proposedRect.Left + minimumOuterWidth;
                }

                Marshal.StructureToPtr(proposedRect, lParam, false);
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void EnforceMinimumWidthForWindowPos(IntPtr hwnd, IntPtr lParam, HwndSource source)
        {
            var windowPos = Marshal.PtrToStructure<NativeWindowPos>(lParam);
            if ((windowPos.Flags & SwpNoSize) != 0 || windowPos.Cy <= 0 ||
                !GetWindowRect(hwnd, out var windowRect) ||
                !GetClientRect(hwnd, out var clientRect))
            {
                return;
            }

            var nonClientWidth = windowRect.Right - windowRect.Left - (clientRect.Right - clientRect.Left);
            var nonClientHeight = windowRect.Bottom - windowRect.Top - (clientRect.Bottom - clientRect.Top);
            var scale = source.CompositionTarget.TransformToDevice;
            var proposedHeight = (windowPos.Cy - nonClientHeight) / scale.M22;
            var minimumWidth = GetMinimumWidth(proposedHeight, MinHeight, MaxHeight);
            var minimumOuterWidth = (int)Math.Ceiling(minimumWidth * scale.M11 + nonClientWidth);

            if (windowPos.Cx < minimumOuterWidth)
            {
                windowPos.Cx = minimumOuterWidth;
                Marshal.StructureToPtr(windowPos, lParam, false);
            }
        }

        private void LayoutRoot_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            MinWidth = GetMinimumWidth(e.NewSize.Height, MinHeight, MaxHeight);
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;
            AppDialog.Attach(ShowMessageAsync);

            if (DataContext is MainViewModel vm)
            {
                await vm.InitializeCommand.ExecuteAsync(null);
                if (IsVisible) await vm.SettingsViewModel.CheckUpdatesAsync(startup: true);
            }
        }

        private TaskCompletionSource<bool>? _messageResult;

        private async Task<bool> ShowMessageAsync(string message, string title, MessageBoxImage image, DialogAction? action, string? releaseNotes)
        {
            var previousFocus = Keyboard.FocusedElement;
            _messageResult = new(TaskCreationOptions.RunContinuationsAsynchronously);
            MessageTitle.Text = title;
            MessageBody.Text = message;
            ReleaseNotes.SetNotes(releaseNotes);
            Changelog.Visibility = releaseNotes == null ? Visibility.Collapsed : Visibility.Visible;
            if (releaseNotes != null) NotesScroll.ResetScroll();
            MessageIcon.Text = image switch
            {
                MessageBoxImage.Warning => "\uE7BA",
                MessageBoxImage.Error => "\uEA39",
                _ => "\uE946"
            };
            var exitSync = action == DialogAction.ExitSync;
            var destructive = action?.Destructive == true;
            var confirm = action != null;
            // Keep the safer choice prominent for irreversible actions and early exit.
            var emphasizeCancel = destructive || exitSync;
            AcceptMessage.SetResourceReference(StyleProperty, emphasizeCancel ? "DialogActionButton" : "DialogPrimaryButton");
            DeclineMessage.SetResourceReference(StyleProperty, emphasizeCancel ? "DialogPrimaryButton" : "DialogActionButton");
            ButtonInteractionBehavior.SetIsDestructive(AcceptMessage, destructive);
            AcceptMessage.Content = action?.Accept ?? "OK";
            DeclineMessage.Content = action?.Cancel;
            DeclineMessage.Visibility = confirm ? Visibility.Visible : Visibility.Collapsed;
            AppContent.IsEnabled = false;
            MessageOverlay.Visibility = Visibility.Visible;
            MessageScroll.ResetScroll();
            try
            {
                await Dispatcher.InvokeAsync(() => (confirm ? DeclineMessage : AcceptMessage).Focus(),
                    System.Windows.Threading.DispatcherPriority.Loaded);
                if (exitSync)
                {
                    if (SyncCoordinator.SyncNowAsync is not { } upload)
                        return false;

                    return await ExitSync.RunAsync(upload, _messageResult.Task, TimeSpan.FromSeconds(15));
                }
                return await _messageResult.Task;
            }
            finally
            {
                _messageResult = null;
                MessageOverlay.Visibility = Visibility.Collapsed;
                AppContent.IsEnabled = true;
                if (title != AppDialog.ValidationTitle || !FocusInvalidField())
                    Keyboard.Focus(previousFocus);
            }
        }

        private void Message_Click(object sender, RoutedEventArgs e) =>
            _messageResult?.TrySetResult(sender == AcceptMessage);

        private void Browse(bool forward)
        {
            if (!_closing && _messageResult == null && DataContext is MainViewModel vm)
                vm.NavigateHistory(forward);
        }

        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2)
            {
                e.Handled = true;
                Browse(e.ChangedButton == MouseButton.XButton2);
                return;
            }
            DismissBackgroundFocus();
            base.OnPreviewMouseDown(e);
        }

        // Suppress the matching release so Windows cannot also issue a browser command.
        protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
        {
            if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2)
                e.Handled = true;
            else
                base.OnPreviewMouseUp(e);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (HandleEditorShortcut(key, e.IsRepeat))
            {
                e.Handled = true;
                return;
            }
            if (key is Key.BrowserBack or Key.BrowserForward ||
                (Keyboard.Modifiers == ModifierKeys.Alt && key is Key.Left or Key.Right))
            {
                e.Handled = true;
                if (!e.IsRepeat) Browse(key is Key.BrowserForward or Key.Right);
                return;
            }
            base.OnPreviewKeyDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            // Let controls such as an expanded ComboBox consume Escape first.
            if (e.Handled || e.Key != Key.Escape || DataContext is not MainViewModel vm)
                return;

            // Match the overlay order in MainWindow.xaml, regardless of keyboard focus.
            e.Handled = true;
            if (e.IsRepeat || _messageResult != null || vm.IsSyncChoiceViewOpen)
                return;

            var close = vm.TopCloseCommand;
            if (close?.CanExecute(null) == true)
                close.Execute(null);
        }

        private async void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_allowClose)
                return;

            e.Cancel = true;
            if (_closing || _messageResult != null || DataContext is not MainViewModel vm || vm.DownloadCommand.IsRunning || vm.IsCheckingUpload || vm.SyncChoiceViewModel.GetCloudCommand.IsRunning)
                return;

            _closing = true;
            try
            {
                if (!vm.FlushProgress() || !await vm.ConfirmDiscardAsync()) return;
                if (vm.NeedsExitSync())
                {
                    var exit = await AppDialog.ShowAsync(
                        "Bookmark App will close automatically when the upload finishes.",
                        "Syncing to cloud", MessageBoxImage.Information, DialogAction.ExitSync);
                    if (!exit)
                        return;
                }

                vm.ListItemDetailViewModel.ScrapingViewModel.StartScrapingCommand.Cancel();
                await SaveSettingsAsync();
                _allowClose = true;
                Application.Current.Shutdown();
            }
            finally
            {
                _closing = false;
            }
        }

        private static AppSettings LoadSettings()
        {
            var settings = AppSettingsStore.Current;
            if (AppSettingsStore.LoadError is { } ex)
            {
                AppDialog.Show(
                    $"Window settings could not be loaded. Default settings will be used.\n\n{ex.Message}",
                    "Settings warning", MessageBoxImage.Warning);
            }
            return settings;
        }

        private async Task SaveSettingsAsync()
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
                await AppDialog.ShowAsync(
                    $"Window settings could not be saved.\n\n{ex.Message}",
                    "Settings warning", MessageBoxImage.Warning);
            }
        }

        private void OnSourceInitialized(object sender, System.EventArgs e)
        {
            var defaultWorkArea = SystemParameters.WorkArea;
            MinHeight = defaultWorkArea.Height * 0.36;
            MaxHeight = SystemParameters.PrimaryScreenHeight;
            MinWidth = MinHeight * (16.0 / 9.0);
            if (PresentationSource.FromVisual(this) is HwndSource source)
            {
                source.AddHook(MainWindowHook);
                void ApplyTheme(Models.Theme theme) => WindowAppearance.Apply(this, source.Handle, theme);
                ApplyTheme(ThemeService.Current);
                ThemeService.ThemeApplied += ApplyTheme;
                Closed += (_, _) => ThemeService.ThemeApplied -= ApplyTheme;
            }

            var savedWindow = _settings.MainWindow;
            if (savedWindow is not null &&
                double.IsFinite(savedWindow.Left) &&
                double.IsFinite(savedWindow.Top) &&
                double.IsFinite(savedWindow.Width) &&
                double.IsFinite(savedWindow.Height) &&
                savedWindow.Height >= MinHeight &&
                savedWindow.Width >= GetMinimumWidth(savedWindow.Height, MinHeight, MaxHeight))
            {
                Height = Math.Min(savedWindow.Height, SystemParameters.VirtualScreenHeight);
                MinWidth = GetMinimumWidth(Height, MinHeight, MaxHeight);
                Width = Math.Min(savedWindow.Width, SystemParameters.VirtualScreenWidth);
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
            MinWidth = GetMinimumWidth(Height, MinHeight, MaxHeight);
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
