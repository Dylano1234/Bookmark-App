using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Services;
using Bookmark_App.ViewModels;
using Moq;

namespace Bookmark_App.Tests;

public class EditorDraftTests
{
    [Fact]
    public void ItemDraftDoesNotMutateCardAndRevertingClearsWarning()
    {
        var genres = new Mock<IGenreRepository>();
        genres.Setup(r => r.GetAll()).Returns([]);
        var editor = new ListItemDetailViewModel(null!, new ItemService(Mock.Of<IItemRepository>()),
            new GenreService(genres.Object));
        var original = new ListItem { title = "Saved", IncrementAmount = 1, coverImage = [1] };
        editor.BeginEdit(original);
        Assert.False(editor.HasUnsavedChanges);
        var draft = editor.CurrentListItem!;
        draft.title = "Edited";
        Assert.Equal("Saved", original.title);
        Assert.True(editor.HasUnsavedChanges);
        draft.title = "Saved";
        editor.Numbers!.Amount = "";
        Assert.True(editor.HasUnsavedChanges);
        editor.Numbers.Amount = "1.00";
        Assert.False(editor.HasUnsavedChanges);
        draft.coverImage = null;
        Assert.True(editor.HasUnsavedChanges);
        draft.coverImage = [1];
        editor.Genre1 = new Genre { id = 4 };
        Assert.True(editor.HasUnsavedChanges);
        editor.Genre1 = new Genre { id = -1 };
        Assert.False(editor.HasUnsavedChanges);
    }

    [Fact]
    public void ListDraftTracksDisplayNamesAndCoverIndependently()
    {
        var list = new List { title = "Books" };
        var editor = new ListCreationViewModel(null!) { CurrentList = list, ListTitle = list.title };
        editor.LoadLabels(list.Labels);
        Assert.False(editor.HasUnsavedChanges);
        editor.Fields[0].Value = "Chapters";
        Assert.True(editor.HasUnsavedChanges);
        editor.Fields[0].Value = "";
        editor.CoverImageData = [2];
        Assert.True(editor.HasUnsavedChanges);
        editor.CoverImageData = null;
        Assert.False(editor.HasUnsavedChanges);
    }
}
