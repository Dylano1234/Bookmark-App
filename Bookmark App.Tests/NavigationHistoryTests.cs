using Bookmark_App.Models;
using Bookmark_App.ViewModels;

namespace Bookmark_App.Tests;

public class NavigationHistoryTests
{
    private static readonly Destination Home = new(Screen.Home);
    private static readonly Destination List = new(Screen.List, 1);
    private static readonly Destination Editor = new(Screen.ItemEditor, 1, 42);

    private static Destination Move(NavigationHistory history, bool forward = false)
    {
        history.Move(forward, _ => true);
        return history.Current;
    }

    [Fact]
    public void ListEditorReturnsToFilteredPageAndDeletionRemovesBoth()
    {
        var history = new NavigationHistory();
        var page = List with { Page = 3, Search = "hero", Status = ItemStatus.InProgress };
        var editor = new Destination(Screen.ListEditor, page.ListId);
        history.Visit(page);
        history.Visit(editor);
        history.Dismiss(Screen.ListEditor);
        Assert.Equal(page, history.Current);
        Assert.Equal(editor, Move(history, true));
        history.RemoveList(1);
        history.Visit(Home);
        Assert.Equal(Home, Move(history));
        Assert.Equal(Home, Move(history, true));
    }

    [Fact]
    public void RestoresPagesAndNestedEditorsInOrder()
    {
        var history = new NavigationHistory();
        var page = List with { Page = 2, Status = ItemStatus.Completed, GenreId = 4, Search = "test", Sort = "Title Descending" };
        var scrape = Editor with { Screen = Screen.Scraping };
        history.Visit(List);
        history.Visit(page);
        history.Visit(Editor);
        history.Visit(scrape);
        history.Dismiss(Screen.Scraping);
        Assert.Equal(Editor, history.Current);
        history.Dismiss(Screen.ItemEditor);
        Assert.Equal(page, history.Current);
        Assert.Equal(List, Move(history));
        Assert.Equal(Home, Move(history));
        Assert.Equal(List, Move(history, true));
        Assert.Equal(page, Move(history, true));
        Assert.Equal(Editor, Move(history, true));
        Assert.Equal(scrape, Move(history, true));
    }

    [Fact]
    public void BranchingClearsForwardAndRepeatedVisitsDoNotDuplicate()
    {
        var history = new NavigationHistory();
        history.Visit(List);
        history.Visit(Editor);
        history.Dismiss(Screen.ItemEditor);
        var settings = new Destination(Screen.Settings);
        history.Visit(settings);
        history.Visit(settings);
        history.Dismiss(Screen.Settings);
        Assert.Equal(List, history.Current);
        Assert.Equal(settings, Move(history, true));
        Assert.Equal(settings, Move(history, true));
    }

    [Fact]
    public void DeletingListRemovesAllItsPagesAndSkipsAdjacentDuplicates()
    {
        var history = new NavigationHistory();
        var other = new Destination(Screen.List, 2);
        history.Visit(other);
        history.Visit(Home);
        history.Visit(List);
        history.Visit(List with { Page = 2 });
        history.Visit(Home);
        history.Visit(new(Screen.ListEditor, 1));
        history.RemoveList(1);
        Assert.Equal(Home, history.Current);
        Assert.Equal(other, Move(history));
        Assert.Equal(Home, Move(history, true));
        Assert.Equal(Home, Move(history, true));
    }

    [Fact]
    public void DeletedItemCannotBeReopenedThroughScraping()
    {
        var history = new NavigationHistory();
        history.Visit(List);
        history.Visit(Editor);
        history.Visit(Editor with { Screen = Screen.Scraping });
        history.Dismiss(Screen.Scraping);
        history.RemoveItem(1, 42);
        Assert.Equal(List, history.Current);
        Assert.Equal(List, Move(history, true));
    }

    [Fact]
    public void SkipsMissingPagesInBothDirections()
    {
        var history = new NavigationHistory();
        history.Visit(List);
        history.Visit(List with { Page = 2 });
        history.Visit(Home);
        history.Move(false, d => d.Page == 1);
        Assert.Equal(List, history.Current);
        Assert.Equal(Home, Move(history, true));
        history.Visit(List);
        history.Visit(List with { Page = 2 });
        Move(history);
        Move(history);
        history.Move(true, d => d.Page == 2);
        Assert.Equal(2, history.Current.Page);
    }

    [Fact]
    public void SavingDiscardsEditorAndClampedPageDoesNotRequireTwoBackClicks()
    {
        var history = new NavigationHistory();
        history.Visit(List);
        history.Visit(List with { Page = 2 });
        history.Visit(Editor);
        history.Dismiss(Screen.ItemEditor, committed: true);
        history.UpdatePage(List);
        Assert.Equal(List, Move(history, true));
        Assert.Equal(Home, Move(history));
    }

    [Fact]
    public void BoundedHistoryResetsWhenDatabaseChanges()
    {
        var history = new NavigationHistory();
        for (int i = 1; i <= 25; i++) history.Visit(List with { Page = i });
        for (int i = 0; i < 30; i++) Move(history);
        Assert.Equal(6, history.Current.Page);
        history.Reset(Home);
        Assert.Equal(Home, Move(history, true));
        Assert.Equal(Home, Move(history));
    }
}
