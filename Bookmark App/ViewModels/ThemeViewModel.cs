using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace Bookmark_App.ViewModels
{
    public partial class ThemeViewModel : ObservableObject
    {
        private readonly MainViewModel _main;

        public ObservableCollection<ThemeItemViewModel> Themes { get; } = new();

        /// <summary>The theme editor: one entry per color group, grouped by category.</summary>
        public IReadOnlyList<ThemeColorCategory> EditorCategories { get; }

        public IReadOnlyList<ThemeColorEntry> EditorColors { get; }

        /// <summary>Raised when any editor color changes, so the mockup can repaint.</summary>
        public event EventHandler? EditorColorsChanged;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ApplyThemeCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteThemeCommand))]
        [NotifyCanExecuteChangedFor(nameof(LoadIntoEditorCommand))]
        private ThemeItemViewModel? selectedTheme;

        [ObservableProperty]
        private ThemeColorEntry? activeColor;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateThemeCommand))]
        private string newThemeName = string.Empty;

        [ObservableProperty]
        private string? errorMessage;

        public ThemeViewModel(MainViewModel main)
        {
            _main = main;

            EditorColors = ThemeColors.All.Select(info => new ThemeColorEntry(info, info.DarkDefault)).ToList();
            foreach (var entry in EditorColors)
            {
                entry.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ThemeColorEntry.Color))
                        EditorColorsChanged?.Invoke(this, EventArgs.Empty);
                };
            }

            EditorCategories = EditorColors
                .GroupBy(entry => entry.Info.Category)
                .Select(group => new ThemeColorCategory(group.Key, group.ToList()))
                .ToList();

            LoadEditor(ThemeService.Current);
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

        public IReadOnlyDictionary<ThemeColor, Color> GetEditorColors() =>
            EditorColors.ToDictionary(entry => entry.Info.Group, entry => entry.Color);

        public void Open()
        {
            ErrorMessage = null;
            RefreshThemes();
        }

        public void RefreshThemes()
        {
            var selectedName = SelectedTheme?.Name ?? ThemeService.Current.Name;
            Themes.Clear();
            foreach (var theme in ThemeService.GetAll())
            {
                Themes.Add(new ThemeItemViewModel(theme,
                    string.Equals(theme.Name, ThemeService.Current.Name, StringComparison.OrdinalIgnoreCase)));
            }

            SelectedTheme = Themes.FirstOrDefault(t => string.Equals(t.Name, selectedName, StringComparison.OrdinalIgnoreCase))
                            ?? Themes.FirstOrDefault(t => t.IsApplied);
        }

        private void LoadEditor(Theme theme)
        {
            foreach (var entry in EditorColors)
                entry.Color = theme[entry.Info.Group];
        }

        private bool HasSelection() => SelectedTheme is not null;

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void ApplyTheme()
        {
            if (SelectedTheme is null)
                return;
            ErrorMessage = null;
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

            SelectedTheme = null;
            ThemeService.Delete(item.Theme);
        }

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void LoadIntoEditor()
        {
            if (SelectedTheme is null)
                return;
            LoadEditor(SelectedTheme.Theme);
        }

        private bool CanCreate() => !string.IsNullOrWhiteSpace(NewThemeName);

        [RelayCommand(CanExecute = nameof(CanCreate))]
        private void CreateTheme()
        {
            var validation = ThemeService.ValidateName(NewThemeName);
            if (!validation.IsSuccess)
            {
                ErrorMessage = validation.ErrorMessage;
                return;
            }

            var theme = ThemeService.Create(NewThemeName, GetEditorColors());
            ErrorMessage = null;
            NewThemeName = string.Empty;
            SelectedTheme = Themes.FirstOrDefault(t => t.Theme.Id == theme.Id);
        }

        public void SelectColor(ThemeColor group)
        {
            ActiveColor = EditorColors.First(entry => entry.Info.Group == group);
        }

        [RelayCommand]
        private void Close()
        {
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

    public sealed class ThemeItemViewModel
    {
        public ThemeItemViewModel(Theme theme, bool isApplied)
        {
            Theme = theme;
            IsApplied = isApplied;
            Swatches = new[]
            {
                ThemeColor.Sidebar, ThemeColor.Background, ThemeColor.Surface,
                ThemeColor.Control, ThemeColor.Text, ThemeColor.StatusInProgress
            }.Select(group =>
            {
                var brush = new SolidColorBrush(theme[group]);
                brush.Freeze();
                return (Brush)brush;
            }).ToList();
        }

        public Theme Theme { get; }
        public string Name => Theme.Name;
        public bool IsBuiltIn => Theme.IsBuiltIn;
        public bool IsApplied { get; }
        public IReadOnlyList<Brush> Swatches { get; }

        public override string ToString() => Name;
    }
}
