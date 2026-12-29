using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Services;
using Bookmark_App.ViewModels;
using Moq;

namespace Bookmark_App.Tests;

public class ListViewTests
{
    private readonly Mock<IItemRepository> items = new();
    private readonly List list = new();

    private ListViewModel Create(int total = 0, int planning = 0)
    {
        list.Labels.Set("Planning", "Plan to Read");
        items.Setup(r => r.GetStatusCounts(list, It.IsAny<Genre>(), It.IsAny<string>()))
            .Returns(new Dictionary<ItemStatus, int> { [ItemStatus.All] = total, [ItemStatus.Planning] = planning });
        items.Setup(r => r.GetAllByList(list, It.IsAny<Genre>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<ItemStatus>(), It.IsAny<int>(), It.IsAny<int>())).Returns([]);
        var genres = new Mock<IGenreRepository>();
        genres.Setup(r => r.GetAll()).Returns([new Genre { id = 4, name = "Fantasy" }]);
        return new ListViewModel(list, new ItemService(items.Object), new GenreService(genres.Object));
    }

    [Fact]
    public void InlineRatingValidatesBeforeWritingAndCanBeCleared()
    {
        var page = Create();
        var item = new ListItem { id = 4, rating = 7 };
        foreach (var input in new[] { "abc", "-1", "0.5", "11" })
            Assert.NotEmpty(page.ChangeRating(item, input));
        items.Verify(r => r.UpdateRating(4, It.IsAny<decimal?>()), Times.Never);
        Assert.Equal(7m, item.rating);
        Assert.Empty(page.ChangeRating(item, "8.5"));
        Assert.Equal(8.5m, item.rating);
        items.Verify(r => r.UpdateRating(4, 8.5m), Times.Once);
        Assert.Empty(page.ChangeRating(item, ""));
        Assert.Null(item.rating);
        items.Verify(r => r.UpdateRating(4, null), Times.Once);
    }

    [Fact]
    public void PaginationUsesSelectedStatusAndClampsJumps()
    {
        var page = Create(41, 12);
        Assert.True(page.HasPages);
        Assert.Equal(3, page.TotalPages);
        Assert.False(page.FirstPageCommand.CanExecute(null));
        Assert.False(page.PreviousPageCommand.CanExecute(null));
        page.GoToPage(99);
        Assert.Equal(3, page.CurrentPage);
        Assert.False(page.NextPageCommand.CanExecute(null));
        Assert.False(page.LastPageCommand.CanExecute(null));
        Assert.True(page.PreviousPageCommand.CanExecute(null));
        page.SetStatusCommand.Execute(ItemStatus.Planning);
        Assert.Equal(1, page.CurrentPage);
        Assert.False(page.HasPages);
        Assert.Equal(1, page.TotalPages);
        Assert.False(page.FirstPageCommand.CanExecute(null));
        Assert.False(page.PreviousPageCommand.CanExecute(null));
        Assert.False(page.NextPageCommand.CanExecute(null));
        Assert.False(page.LastPageCommand.CanExecute(null));
        Assert.Equal("Plan to Read", page.StatusLabels["Planning"].Name);
        Assert.Equal(12, page.StatusLabels["Planning"].Count);
        Assert.Equal(41, page.StatusLabels["All"].Count);
    }

    [Fact]
    public void DistinguishesEmptyListsFromFilteredResultsAndClearsAllFilters()
    {
        var page = Create();
        Assert.True(page.IsEmptyList);
        Assert.False(page.NoMatches);
        items.Setup(r => r.GetItemCount(list, null!, "", ItemStatus.All)).Returns(3);
        page.FilteringTitle = "  book  ";
        page.SelectedGenreSortOption = page.Genres[1];
        page.SetStatusCommand.Execute(ItemStatus.Completed);
        items.Verify(r => r.GetStatusCounts(list, page.Genres[1], "book"), Times.AtLeastOnce);
        Assert.True(page.NoMatches);
        Assert.False(page.IsEmptyList);
        page.ClearFiltersCommand.Execute(null);
        Assert.False(page.HasFilters);
        Assert.Equal(ItemStatus.All, page.Status);
        Assert.Equal(-1, page.SelectedGenreSortOption!.id);
        Assert.Equal("", page.FilteringTitle);
    }

    [Fact]
    public void SidebarSelectionUsesListIdentityAfterReload()
    {
        list.id = 42;
        var page = Create();
        var converter = new Converters.ActiveDestinationConverter();
        bool Selected(List destination) => (bool)converter.Convert([page, destination], typeof(bool),
            null!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(Selected(new List { id = 42 }));
        Assert.False(Selected(new List { id = 43 }));
    }

    [Fact]
    public void StatusChangePreservesFiltersAndNeverSavesAll()
    {
        var page = Create(41, 12);
        page.SetStatusCommand.Execute(ItemStatus.Planning);
        var item = new ListItem { id = 7, status = ItemStatus.Planning };
        page.ChangeStatus(item, ItemStatus.Planning);
        items.Verify(r => r.UpdateStatus(7, ItemStatus.Planning), Times.Never);
        page.ChangeStatus(item, ItemStatus.Completed);
        items.Verify(r => r.UpdateStatus(7, ItemStatus.Completed), Times.Once);
        Assert.Equal(ItemStatus.Planning, page.Status);
        Assert.Throws<ArgumentOutOfRangeException>(() => page.ChangeStatus(item, ItemStatus.All));
        items.Verify(r => r.UpdateStatus(7, ItemStatus.All), Times.Never);
    }

    [Fact]
    public void RapidIncrementsShowImmediatelyAndWriteOncePerItem()
    {
        var page = Create();
        var item = new ListItem { id = 8, progressCurrent = 2, progressMax = 2,
            IncrementAmount = 0.1m, IncrementLimit = 0.1m };
        page.IncrementProgressCommand.Execute(item);
        Assert.Equal(2.1m, item.progressCurrent);
        page.IncrementProgressCommand.Execute(item);
        Assert.Equal(3.1m, item.progressCurrent);
        Assert.Equal(3.1m, item.progressMax);
        items.Verify(r => r.UpdateProgress(8, It.IsAny<decimal>(), It.IsAny<decimal>()), Times.Never);
        page.FlushProgress();
        page.FlushProgress();
        items.Verify(r => r.UpdateProgress(8, 3.1m, 3.1m), Times.Once);
    }
}
