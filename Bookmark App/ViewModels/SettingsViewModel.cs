using Bookmark_App.Models;
using Bookmark_App.Services;
using Bookmark_App.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Input;

namespace Bookmark_App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel main;

    public SettingsViewModel(MainViewModel main)
    {
        this.main = main;
        CloseCommand = new RelayCommand(() =>
        {
            if (main.DownloadCommand.IsRunning) return;
            ShortcutsOpen = false;
            main.IsSettingsViewOpen = false;
        });
    }

    public ICommand CloseCommand { get; }
    public IReadOnlyList<Theme> Themes => ThemeService.Themes;

    public Theme SelectedTheme
    {
        get => ThemeService.Current;
        set
        {
            if (value is null || value == SelectedTheme)
                return;

            ThemeService.Apply(value);
            AppSettingsStore.Current.SelectedTheme = value.Name;
            OnPropertyChanged();
            Save();
        }
    }

    public bool ShowListWatermark
    {
        get => AppSettingsStore.Current.ShowListWatermark;
        set
        {
            if (value == ShowListWatermark)
                return;

            AppSettingsStore.Current.ShowListWatermark = value;
            OnPropertyChanged();
            Save();
        }
    }

    public bool ShowStatusGradient
    {
        get => AppSettingsStore.Current.ShowStatusGradient;
        set
        {
            if (value == ShowStatusGradient)
                return;

            AppSettingsStore.Current.ShowStatusGradient = value;
            OnPropertyChanged();
            Save();
        }
    }

    public bool IsSidebarCollapsed
    {
        get => AppSettingsStore.Current.IsSidebarCollapsed;
        set
        {
            if (value == IsSidebarCollapsed)
                return;

            AppSettingsStore.Current.IsSidebarCollapsed = value;
            OnPropertyChanged();
            Save();
        }
    }

    private static void Save()
    {
        try
        {
            AppSettingsStore.Save(AppSettingsStore.Current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            AppDialog.Show($"Could not save your settings.\n\n{ex.Message}",
                "Settings warning", MessageBoxImage.Warning);
        }
    }
}
