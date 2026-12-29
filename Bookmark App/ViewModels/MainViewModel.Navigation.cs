using Bookmark_App.Models;
using System.Windows.Input;

namespace Bookmark_App.ViewModels;

public partial class MainViewModel
{
    private readonly NavigationHistory history = new();
    private bool restoringHistory;

    internal ICommand? TopCloseCommand => IsSyncChoiceViewOpen ? null
        : IsListItemDetailViewOpen
            ? ListItemDetailViewModel.IsScrapingViewOpen
                ? ListItemDetailViewModel.ScrapingViewModel.CloseScrapingViewCommand
                : CloseListItemDetailViewCommand
        : IsCreateListOpen ? CloseCreateListCommand
        : IsSettingsViewOpen ? SettingsViewModel.CloseCommand
        : null;

    internal void NavigateHistory(bool forward)
    {
        if (restoringHistory || IsSyncChoiceViewOpen || SyncChoiceViewModel.GetCloudCommand.IsRunning ||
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
        var view = new ListViewModel(list, _itemService, _genreService);
        if (page != null)
        {
            view.RestorePage(page);
            if (view.CurrentPage != page.Page) return false;
        }
        view.PageChanged += () =>
        {
            if (CurrentViewModel == view && TopCloseCommand == null && !IsSyncChoiceViewOpen)
                Track(view.Location);
        };
        CurrentViewModel = view;
        Track(view.Location);
        return true;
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
    internal void ForgetList(int id) => history.RemoveList(id);
}
