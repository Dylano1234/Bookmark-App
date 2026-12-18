using Bookmark_App.Models;

namespace Bookmark_App.Tests;

public class ListItemTests
{
    [Fact]
    public void ProgressText_WholeValues_DoesNotShowDecimalPlaces()
    {
        var item = new ListItem
        {
            progressCurrent = 2m,
            progressMax = 5m
        };

        Assert.Equal("2 / 5", item.ProgressText);
    }

    [Fact]
    public void ProgressText_FractionalValues_ShowsMeaningfulDecimalPlaces()
    {
        var item = new ListItem
        {
            progressCurrent = 2.5m,
            progressMax = 5.25m
        };

        Assert.Equal("2.5 / 5.25", item.ProgressText);
    }
}
