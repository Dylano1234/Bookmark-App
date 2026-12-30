using Bookmark_App.CloudSync;
using Bookmark_App.DataAccess;
using Bookmark_App.Services;
using Bookmark_App.Settings;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Bookmark_App.Tests;

public class SettingsOptionsTests
{
    [Fact]
    public void ReleaseIncludesGitHubChangelog()
    {
        var release = ReleaseCheck.Parse("""{"tag_name":"v2.1.0","body":"## Fixed\r\n- **Scrolling**"}""");
        Assert.Equal(new Version(2, 1, 0), release.Version);
        Assert.Equal("## Fixed\r\n- **Scrolling**", release.Notes);
    }

    [Theory]
    [InlineData("{\"tag_name\":\"v2.1.0\"}")]
    [InlineData("{\"tag_name\":\"v2.1.0\",\"body\":null}")]
    [InlineData("{\"tag_name\":\"v2.1.0\",\"body\":\"   \"}")]
    public void EmptyReleaseNotesKeepCompactDialog(string json) =>
        Assert.Null(ReleaseCheck.Parse(json).Notes);

    [Theory]
    [InlineData("1.8.1", null, false, false)]
    [InlineData("1.9.0", null, true, false)]
    [InlineData("1.10.0", null, true, true)]
    [InlineData("1.10.0", "1.10.0", true, false)]
    [InlineData("1.10.0", "1.10.0", false, true)]
    [InlineData("1.11.0", "1.10.0", true, true)]
    public void ReleaseNotification(string release, string? dismissed, bool startup, bool expected)
    {
        Assert.Equal(expected, ReleaseCheck.ShouldNotify(new Version(release), new Version(1, 9, 0), dismissed, startup));
    }

    [Fact]
    public async Task DownloadExcludesOtherTransfersUntilFinished()
    {
        int uploads = 0;
        using var scheduler = new SyncDebounceScheduler(_ => { uploads++; return Task.CompletedTask; }, _ => Task.FromResult(true));
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = scheduler.RequestDownloadAsync(() => release.Task);
        Assert.False(await scheduler.RequestUploadAsync(() => Task.FromResult(true)));
        Assert.False(await scheduler.RequestDownloadAsync(() => Task.CompletedTask));
        release.SetResult(true);
        Assert.True(await pending);
        Assert.Equal(0, uploads);
        Assert.True(await scheduler.RequestUploadAsync(() => Task.FromResult(true)));
        Assert.Equal(1, uploads);
    }

    [Fact]
    public void RejectsUnrelatedDatabase()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        Assert.Throws<InvalidDataException>(() => DatabaseSnapshotService.ValidateRestore(db));
    }

    [Fact]
    public void PreferencesPreservePerListFilters()
    {
        var settings = new AppSettings { RememberFilters = true, ItemsPerPage = 50 };
        settings.Filters[5] = new ListFilters(default, 4, "test", "Status");
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.True(restored.RememberFilters);
        Assert.Equal(50, restored.ItemsPerPage);
        Assert.Equal(settings.Filters[5], restored.Filters[5]);
    }
}
