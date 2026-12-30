using Bookmark_App.DataAccess;
using Bookmark_App.Services;
using Bookmark_App.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using System.Windows;

namespace Bookmark_App.ViewModels;

public partial class SettingsViewModel
{
    private static AppSettings Options => AppSettingsStore.Current;
    public int[] PageSizes { get; } = [10, 20, 30, 50, 100];
    public string[] SortOptions => ListViewModel.SortKeys;
    public string VersionText => $"Bookmark App {ReleaseCheck.Installed}";
    public double ScaleFactor => InterfaceScale / 100d;
    public Thickness DialogMargin => new(50 + (100 - InterfaceScale) * 2);

    public int InterfaceScale
    {
        get => Options.InterfaceScale is >= 70 and <= 120 ? Options.InterfaceScale : 100;
        set
        {
            if (value is < 70 or > 120 || value == InterfaceScale) return;
            Options.InterfaceScale = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ScaleFactor));
            OnPropertyChanged(nameof(DialogMargin));
            Save();
        }
    }

    public int ItemsPerPage
    {
        get => PageSizes.Contains(Options.ItemsPerPage) ? Options.ItemsPerPage : 20;
        set
        {
            if (!PageSizes.Contains(value) || value == ItemsPerPage) return;
            Options.ItemsPerPage = value;
            if (main.CurrentViewModel is ListViewModel page)
            {
                var first = (page.CurrentPage.GetValueOrDefault(1) - 1) * page.ItemsPerPage;
                page.ItemsPerPage = value;
                page.CurrentPage = 1 + first / value;
                page.RefreshItems();
            }
            OnPropertyChanged();
            Save();
        }
    }

    public string DefaultSort
    {
        get => SortOptions.Contains(Options.DefaultSort) ? Options.DefaultSort : "Status";
        set
        {
            if (!SortOptions.Contains(value) || value == DefaultSort) return;
            Options.DefaultSort = value;
            OnPropertyChanged();
            Save();
        }
    }

    public bool SmoothScrolling
    {
        get => Options.SmoothScrolling;
        set { Options.SmoothScrolling = value; OnPropertyChanged(); Save(); }
    }

    public bool ShowStatusCounts
    {
        get => Options.ShowStatusCounts;
        set { Options.ShowStatusCounts = value; OnPropertyChanged(); Save(); }
    }

    public bool RememberFilters
    {
        get => Options.RememberFilters;
        set
        {
            Options.RememberFilters = value;
            if (!value) Options.Filters.Clear();
            else if (main.CurrentViewModel is ListViewModel page) main.RememberList(page);
            OnPropertyChanged();
            Save();
        }
    }

    public bool RememberLastList
    {
        get => Options.RememberLastList;
        set
        {
            Options.RememberLastList = value;
            Options.LastListId = value && main.CurrentViewModel is ListViewModel page ? page.CurrentList.id : null;
            OnPropertyChanged();
            Save();
        }
    }

    [ObservableProperty] private bool shortcutsOpen;
    [RelayCommand] private void ShowShortcuts() => ShortcutsOpen = true;
    [RelayCommand] private void CloseShortcuts() => ShortcutsOpen = false;

    [RelayCommand]
    private void OpenLocation(string key) => Open(key switch
    {
        "Repository" => ReleaseCheck.Repository,
        "Data" => AppDataConfig.AppDataRoot,
        "Themes" => AppDataConfig.ThemesFilePath,
        "Scraping" => AppDataConfig.ScrapingConfigDirectory,
        _ => throw new ArgumentException(nameof(key))
    });

    private static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { AppDialog.Show(ex.Message, "Could not open location", MessageBoxImage.Error); }
    }

    [ObservableProperty] private bool checkingUpdates;
    [RelayCommand] private Task CheckForUpdatesAsync() => CheckUpdatesAsync(startup: false);

    internal async Task CheckUpdatesAsync(bool startup)
    {
        if (CheckingUpdates) return;
        CheckingUpdates = true;
        try
        {
            var latest = await ReleaseCheck.LatestAsync();
            var release = latest.Version;
            if (!ReleaseCheck.ShouldNotify(release, ReleaseCheck.Installed, Options.DismissedRelease, startup))
            {
                if (!startup) AppDialog.Show($"{VersionText} is up to date.", "Check for updates", MessageBoxImage.Information);
                return;
            }
            var notes = await ReleaseCheck.ChangelogAsync(latest, ReleaseCheck.Installed);
            if (await AppDialog.ShowAsync($"Bookmark App {release} is available on GitHub. Your installed version is {ReleaseCheck.Installed}.",
                "Update available", MessageBoxImage.Information, new DialogAction("View release", "Dismiss"), releaseNotes: notes))
                Open(latest.Url);
            else if (startup && Application.Current?.Dispatcher.HasShutdownStarted == false)
            {
                Options.DismissedRelease = release.ToString();
                Save();
            }
        }
        catch (Exception ex)
        {
            if (!startup) AppDialog.Show(ex.Message, "Could not check for updates", MessageBoxImage.Warning);
        }
        finally { CheckingUpdates = false; }
    }
}
