using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bookmark_App.ViewModels
{
    /// <summary>
    /// The theme screen. The theme selected in the list drives the preview and the color editor;
    /// edits to a custom theme are written to that theme and saved shortly after the last change.
    /// Built-in themes are shown read-only.
    /// </summary>
    public partial class ThemeViewModel : ObservableObject
    {
        private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

        private readonly MainViewModel _main;
        private readonly DispatcherTimer _saveTimer;
        private Theme? _pendingSave;
        private bool _isLoadingEditor;

        public ObservableCollection<ThemeItemViewModel> Themes { get; } = new();

        /// <summary>The color editor: one entry per color group, grouped by category.</summary>
        public IReadOnlyList<ThemeColorCategory> EditorCategories { get; }

        public IReadOnlyList<ThemeColorEntry> EditorColors { get; }

        /// <summary>Raised when any editor color changes, so the preview can repaint.</summary>
        public event EventHandler? EditorColorsChanged;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEditable))]
        [NotifyCanExecuteChangedFor(nameof(ApplyThemeCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteThemeCommand))]
        [NotifyCanExecuteChangedFor(nameof(CreateCopyCommand))]
        private ThemeItemViewModel? selectedTheme;

        [ObservableProperty]
        private ThemeColorEntry? activeColor;

        /// <summary>False for built-in themes, whose colors can be inspected but not changed.</summary>
        public bool IsEditable => SelectedTheme is { IsBuiltIn: false };

        // Name popup used by "Create copy" and "Create new".
        [ObservableProperty]
        private bool isNamePopupOpen;

        [ObservableProperty]
        private string namePopupTitle = string.Empty;

        [ObservableProperty]
        private string pendingName = string.Empty;

        [ObservableProperty]
        private string? nameError;

        private Theme? _createFrom;

        public ThemeViewModel(MainViewModel main)
        {
            _main = main;

            _saveTimer = new DispatcherTimer { Interval = SaveDelay };
            _saveTimer.Tick += (_, _) => FlushPendingSave();

            EditorColors = ThemeColors.All.Select(info => new ThemeColorEntry(info, info.DarkDefault)).ToList();
            foreach (var entry in EditorColors)
            {
                entry.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ThemeColorEntry.Color))
                        OnEditorColorChanged(entry);
                };
            }

            EditorCategories = EditorColors
                .GroupBy(entry => entry.Info.Category)
                .Select(group => new ThemeColorCategory(group.Key, group.ToList()))
                .ToList();

            ActiveColor = EditorColors[0];
            ThemeService.ThemesChanged += () => Application.Current.Dispatcher.Invoke(RefreshThemes);
        }

        partial void OnActiveColorChanged(ThemeColorEntry? oldValue, ThemeColorEntry? newValue)
        {
            if (oldValue is not null)
                oldValue.IsActive = false;
            if (newValue is not null)
                newValue.IsActive = true;
        }

        partial void OnSelectedThemeChanging(ThemeItemViewModel? value)
        {
            FlushPendingSave();
        }

        partial void OnSelectedThemeChanged(ThemeItemViewModel? value)
        {
            if (value is not null)
                LoadEditor(value.Theme);
        }

        public IReadOnlyDictionary<ThemeColor, Color> GetEditorColors() =>
            EditorColors.ToDictionary(entry => entry.Info.Group, entry => entry.Color);

        public void Open()
        {
            RefreshThemes();
            // Start on the applied theme each time the screen opens.
            SelectedTheme = Themes.FirstOrDefault(t => t.IsApplied) ?? Themes.FirstOrDefault();
        }

        public void RefreshThemes()
        {
            FlushPendingSave();
            var selectedId = SelectedTheme?.Theme.Id;
            Themes.Clear();
            foreach (var theme in ThemeService.GetAll())
            {
                Themes.Add(new ThemeItemViewModel(theme,
                    string.Equals(theme.Name, ThemeService.Current.Name, StringComparison.OrdinalIgnoreCase)));
            }

            SelectedTheme = Themes.FirstOrDefault(t => t.Theme.Id == selectedId)
                            ?? Themes.FirstOrDefault(t => t.IsApplied)
                            ?? Themes.FirstOrDefault();
        }

        private void LoadEditor(Theme theme)
        {
            _isLoadingEditor = true;
            try
            {
                foreach (var entry in EditorColors)
                    entry.Color = theme[entry.Info.Group];
            }
            finally
            {
                _isLoadingEditor = false;
            }

            EditorColorsChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnEditorColorChanged(ThemeColorEntry entry)
        {
            if (_isLoadingEditor)
                return;

            if (SelectedTheme is { IsBuiltIn: false } item)
            {
                item.Theme[entry.Info.Group] = entry.Color;
                item.RefreshSwatches();
                _pendingSave = item.Theme;
                _saveTimer.Stop();
                _saveTimer.Start();
            }

            EditorColorsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Writes the last edits to the database now instead of after the delay.</summary>
        public void FlushPendingSave()
        {
            _saveTimer.Stop();
            if (_pendingSave is not { } theme)
                return;

            _pendingSave = null;
            try
            {
                ThemeService.SaveColors(theme);
            }
            catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or System.IO.IOException)
            {
                MessageBox.Show(
                    $"The changes to \"{theme.Name}\" could not be saved.\n\n{ex.Message}",
                    "Theme not saved",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private bool HasSelection() => SelectedTheme is not null;

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void ApplyTheme()
        {
            if (SelectedTheme is null)
                return;
            FlushPendingSave();
            ThemeService.Apply(SelectedTheme.Theme);
        }

        private bool CanDelete() => SelectedTheme is { IsBuiltIn: false };

        [RelayCommand(CanExecute = nameof(CanDelete))]
        private void DeleteTheme()
        {
            if (SelectedTheme is not { IsBuiltIn: false } item)
                return;

            var answer = MessageBox.Show(
                $"Delete the theme \"{item.Name}\"? This cannot be undone.",
                "Delete theme",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
                return;

            _saveTimer.Stop();
            _pendingSave = null;
            SelectedTheme = null;
            ThemeService.Delete(item.Theme);
        }

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void CreateCopy()
        {
            if (SelectedTheme is null)
                return;
            OpenNamePopup("Copy theme", $"{SelectedTheme.Name} copy", SelectedTheme.Theme);
        }

        [RelayCommand]
        private void CreateNew()
        {
            OpenNamePopup("New theme", string.Empty, Theme.CreateDark());
        }

        private void OpenNamePopup(string title, string name, Theme createFrom)
        {
            FlushPendingSave();
            _createFrom = createFrom;
            NamePopupTitle = title;
            PendingName = name;
            NameError = null;
            IsNamePopupOpen = true;
        }

        [RelayCommand]
        private void ConfirmName()
        {
            if (!IsNamePopupOpen || _createFrom is null)
                return;

            var validation = ThemeService.ValidateName(PendingName);
            if (!validation.IsSuccess)
            {
                NameError = validation.ErrorMessage;
                return;
            }

            var theme = ThemeService.Create(PendingName, _createFrom.Colors);
            IsNamePopupOpen = false;
            _createFrom = null;
            SelectedTheme = Themes.FirstOrDefault(t => t.Theme.Id == theme.Id) ?? SelectedTheme;
        }

        [RelayCommand]
        private void CancelName()
        {
            IsNamePopupOpen = false;
            _createFrom = null;
        }

        public void SelectColor(ThemeColor group)
        {
            ActiveColor = EditorColors.First(entry => entry.Info.Group == group);
        }

        [RelayCommand]
        private void Close()
        {
            FlushPendingSave();
            IsNamePopupOpen = false;
            _main.IsThemeViewOpen = false;
        }
    }

    public sealed record ThemeColorCategory(string Name, IReadOnlyList<ThemeColorEntry> Entries);

    public partial class ThemeColorEntry : ObservableObject
    {
        public ThemeColorEntry(ThemeColorInfo info, Color color)
        {
            Info = info;
            this.color = color;
        }

        public ThemeColorInfo Info { get; }

        [ObservableProperty]
        private bool isActive;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Brush))]
        [NotifyPropertyChangedFor(nameof(Hex))]
        private Color color;

        public Brush Brush
        {
            get
            {
                var brush = new SolidColorBrush(Color);
                brush.Freeze();
                return brush;
            }
        }

        public string Hex => ThemeColors.ToHex(Color);
    }

    public sealed class ThemeItemViewModel : ObservableObject
    {
        private static readonly ThemeColor[] SwatchGroups =
        [
            ThemeColor.Sidebar, ThemeColor.Background, ThemeColor.Surface,
            ThemeColor.Button, ThemeColor.Text, ThemeColor.StatusInProgress
        ];

        public ThemeItemViewModel(Theme theme, bool isApplied)
        {
            Theme = theme;
            IsApplied = isApplied;
            Swatches = BuildSwatches();
        }

        public Theme Theme { get; }
        public string Name => Theme.Name;
        public bool IsBuiltIn => Theme.IsBuiltIn;
        public bool IsApplied { get; }
        public IReadOnlyList<Brush> Swatches { get; private set; }

        public void RefreshSwatches()
        {
            Swatches = BuildSwatches();
            OnPropertyChanged(nameof(Swatches));
        }

        private IReadOnlyList<Brush> BuildSwatches() => SwatchGroups.Select(group =>
        {
            var brush = new SolidColorBrush(Theme[group]);
            brush.Freeze();
            return (Brush)brush;
        }).ToList();

        public override string ToString() => Name;
    }
}
