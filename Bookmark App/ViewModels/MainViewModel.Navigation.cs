using Bookmark_App.Models;
using Bookmark_App.Settings;
using System.Windows.Input;

namespace Bookmark_App.ViewModels;

public partial class MainViewModel
{
    private readonly NavigationHistory history = new();
    private bool restoringHistory;

    internal ICommand? TopCloseCommand => IsSyncChoiceViewOpen || DownloadCommand.IsRunning ? null
        : SettingsViewModel.ShortcutsOpen ? SettingsViewModel.CloseShortcutsCommand
        : IsListItemDetailViewOpen
            ? ListItemDetailViewModel.IsScrapingViewOpen
                ? ListItemDetailViewModel.ScrapingViewModel.CloseScrapingViewCommand
                : CloseListItemDetailViewCommand
        : IsCreateListOpen ? CloseCreateListCommand
        : IsSettingsViewOpen ? SettingsViewModel.CloseCommand
        : null;

    internal void NavigateHistory(bool forward)
    {
        if (restoringHistory || DownloadCommand.IsRunning || (forward && SettingsViewModel.ShortcutsOpen) || IsSyncChoiceViewOpen || SyncChoiceViewModel.GetCloudCommand.IsRunning ||
            (forward && ListItemDetailViewModel.ScrapingViewModel.StartScrapingCommand.IsRunning))
            return;

        if (!forward && TopCloseCommand is { } close)
        {
            if (close.CanExecute(null)) close.Execute(null);
            return;
        }

        restoringHistory = true;
        try { history.Move(forward, RestoreDestination); }
        finally { restoringHistory = false; }
    }

    private void Track(Destination destination)
    {
        if (!restoringHistory) history.Visit(destination);
    }

    internal void TrackScraping(bool open)
    {
        if (open)
            Track(history.Current with { Screen = Screen.Scraping });
        else
            history.Dismiss(Screen.Scraping);
    }

    private bool ShowList(List list, Destination? page = null)
    {
        if (!FlushProgress()) return false;
        var settings = AppSettingsStore.Current;
        var view = new ListViewModel(list, _itemService, _genreService, SettingsViewModel.ItemsPerPage,
            SettingsViewModel.DefaultSort, settings.RememberFilters ? settings.Filters.GetValueOrDefault(list.id) : null);
        if (page != null)
        {
            view.RestorePage(page);
            if (view.CurrentPage != page.Page) return false;
        }
        view.PageChanged += () =>
        {
            if (CurrentViewModel != view) return;
            RememberList(view);
            if (TopCloseCommand == null && !IsSyncChoiceViewOpen) Track(view.Location);
        };
        CurrentViewModel = view;
        RememberList(view);
        Track(view.Location);
        return true;
    }

    internal void RememberList(ListViewModel view)
    {
        var settings = AppSettingsStore.Current;
        if (settings.RememberLastList) settings.LastListId = view.CurrentList.id;
        if (!settings.RememberFilters) return;
        var location = view.Location;
        settings.Filters[view.CurrentList.id] = new(location.Status, location.GenreId, location.Search, location.Sort);
    }

    private bool RestoreDestination(Destination target)
    {
        // History holds IDs only. Use the refreshed sidebar and page collections.
        var list = Lists.FirstOrDefault(l => l.id == target.ListId);
        if (target.ListId.HasValue && list == null) return false;

        switch (target.Screen)
        {
            case Screen.Home:
                OpenHome();
                return true;
            case Screen.List when list != null:
                return ShowList(list, target);
            case Screen.Settings:
                IsSettingsViewOpen = true;
                return true;
            case Screen.ListEditor when list == null || CurrentViewModel is HomeViewModel ||
                CurrentViewModel is ListViewModel active && active.CurrentList.id == target.ListId:
                if (list == null) OpenCreateList();
                else OpenEditList(list);
                return true;
            case Screen.ItemEditor when CurrentViewModel is ListViewModel page && page._list.id == target.ListId:
                var item = target.ItemId.HasValue ? page.Items.FirstOrDefault(i => i.id == target.ItemId) : new ListItem();
                if (item == null) return false;
                OpenItemEditor(item, !target.ItemId.HasValue);
                return true;
            case Screen.Scraping when IsListItemDetailViewOpen && history.Current.ItemId == target.ItemId:
                ListItemDetailViewModel.OpenScrapingViewCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }

    internal void ForgetItem(int listId, int id) => history.RemoveItem(listId, id);
    internal void ForgetList(int id)
    {
        history.RemoveList(id);
        var settings = AppSettingsStore.Current;
        settings.Filters.Remove(id);
        if (settings.LastListId == id) settings.LastListId = null;
    }
}
