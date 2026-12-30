using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Services;
using Bookmark_App.ViewModels;
using Microsoft.Data.Sqlite;
using Moq;

namespace Bookmark_App.Tests;

public class ListLabelsTests
{
    [Fact]
    public void BlankOverridesRestoreDefaultsIndependently()
    {
        var labels = new ListLabels();
        labels.Set("Planning", "  Plan to Read ");
        labels.Set("Progress", "Chapters");
        var saved = ListLabels.FromJson(labels.ToJson());
        Assert.Equal("Plan to Read", saved.Status(ItemStatus.Planning));
        Assert.Equal("Current Chapters", saved.CurrentProgress);
        Assert.Equal("Max Chapters", saved.MaxProgress);
        Assert.Equal("Increment Chapters", saved.IncrementProgress);
        saved.Set("Planning", "  ");
        Assert.Equal("Planning", saved.Status(ItemStatus.Planning));
        Assert.Equal("Chapters", saved.Progress);
        saved.Set("Progress", "");
        Assert.Equal("Current progress", saved.CurrentProgress);
        Assert.Equal("Max progress", saved.MaxProgress);
        Assert.Null(saved.ToJson());
        Assert.Equal("In Progress", saved.Status(ItemStatus.InProgress));
        Assert.Equal("On Hold", saved.Status(ItemStatus.OnHold));
    }

    [Fact]
    public void LabelsDoNotChangeStatusAndSortKeys()
    {
        var labels = new ListLabels();
        labels.Set("Planning", "Completed");
        labels.Set("Progress", "Title");
        var itemRepo = new Mock<IItemRepository>();
        itemRepo.Setup(r => r.GetAllByList(It.IsAny<List>(), It.IsAny<Genre>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<ItemStatus>(), It.IsAny<int>(), It.IsAny<int>())).Returns([]);
        var genreRepo = new Mock<IGenreRepository>();
        genreRepo.Setup(r => r.GetAll()).Returns([]);
        var items = new ItemService(itemRepo.Object);
        var genres = new GenreService(genreRepo.Object);
        var editor = new ListItemDetailViewModel(null!, items, genres) { Labels = labels };
        Assert.Equal("Completed", editor.Statuses[ItemStatus.Planning]);
        Assert.Equal("Completed", editor.Statuses[ItemStatus.Completed]);
        Assert.False(editor.Statuses.ContainsKey(ItemStatus.All));
        var page = new ListViewModel(new List { Labels = labels }, items, genres);
        Assert.Equal("Title Ascending", page.SortingOptions["Progress Ascending"]);
        Assert.Equal("Title Ascending", page.SortingOptions["Title Ascending"]);
        Assert.Equal("Completed", page.StatusNames["Planning"]);
    }

    [Fact]
    public void CreatingAndEditingOneListDoesNotAffectAnother()
    {
        var repo = new Mock<IListRepository>();
        repo.Setup(r => r.GetAll()).Returns([]);
        var service = new ListService(repo.Object, Mock.Of<IItemRepository>());
        var labels = new ListLabels();
        labels.Set("Progress", "Chapters");
        Assert.True(service.CreateList("Manga", null, out var manga, labels).IsSuccess);
        Assert.True(service.CreateList("Movies", null, out var movies).IsSuccess);
        Assert.Equal("Chapters", manga!.Labels.Progress);
        Assert.Equal("Progress", movies!.Labels.Progress);
        Assert.True(service.UpdateList(manga, "Manga", null, new ListLabels()).IsSuccess);
        Assert.Equal("Progress", manga.Labels.Progress);
    }

    [Fact]
    public void LegacyDatabaseCanBeMigratedRepeatedlyWithoutLosingLabels()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "CREATE TABLE lists (title TEXT); INSERT INTO lists VALUES ('Manga'); CREATE TABLE items (id INTEGER);";
        cmd.ExecuteNonQuery();
        DatabaseInitializer.MigrateDatabase(connection);
        cmd.CommandText = "SELECT display_names FROM lists WHERE title = 'Manga'";
        Assert.Equal(DBNull.Value, cmd.ExecuteScalar());
        var labels = new ListLabels();
        labels.Set("Planning", "Plan to Read");
        cmd.CommandText = "UPDATE lists SET display_names = $labels";
        cmd.Parameters.AddWithValue("$labels", labels.ToJson());
        cmd.ExecuteNonQuery();
        DatabaseInitializer.MigrateDatabase(connection);
        cmd.CommandText = "SELECT display_names FROM lists";
        Assert.Equal("Plan to Read", ListLabels.FromJson((string?)cmd.ExecuteScalar()).Status(ItemStatus.Planning));
    }
}
