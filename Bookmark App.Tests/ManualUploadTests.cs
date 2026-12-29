using Bookmark_App.CloudSync;
using Bookmark_App.Models;

namespace Bookmark_App.Tests;

public class ManualUploadTests
{
    private static readonly DateTime Baseline = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string Hash = new('A', 64);

    [Fact]
    public void DownloadTimeDoesNotHideACloudEditAfterTheRestoredSnapshot()
    {
        var state = new SyncState
        {
            RestoredSnapshotCreatedUtc = Baseline,
            LastSyncedUtc = Baseline.AddHours(2)
        };
        var backup = new CloudBackup("snapshot", "manifest", Hash, "remote", Baseline.AddHours(1));
        Assert.True(backup.NeedsConfirmation(state));
    }

    [Theory]
    [InlineData("local", 1, true, false)]
    [InlineData("remote", 1, true, false)]
    [InlineData("local", -1, false, false)]
    [InlineData("remote", -1, false, false)]
    [InlineData("remote", 1, false, true)]
    [InlineData("remote", 0, false, true)]
    [InlineData("local", 1, false, true)]
    public void ChecksContentBeforeTimestamps(string device, int minutes, bool unchanged, bool warn)
    {
        var state = new SyncState
        {
            DeviceId = "local",
            LastSyncedUtc = Baseline,
            LastSyncedSnapshotSha256 = unchanged ? Hash.ToLowerInvariant() : new string('B', 64)
        };
        var backup = new CloudBackup("snapshot", "manifest", Hash, device, Baseline.AddMinutes(minutes));
        Assert.Equal(warn, backup.NeedsConfirmation(state));
    }

    [Theory]
    [InlineData("local", false)]
    [InlineData("remote", true)]
    public void MissingHistoryUsesInstallationIdentity(string device, bool warn)
    {
        var backup = new CloudBackup("snapshot", "manifest", Hash, device, Baseline);
        Assert.Equal(warn, backup.NeedsConfirmation(new SyncState { DeviceId = "local" }));
    }

    [Fact]
    public void ConflictDisplaysTheInspectedDeviceAndRefreshesWhenItChanges()
    {
        var manifest = new SyncManifest
        {
            DeviceId = "abc", DeviceName = "Laptop", SnapshotCreatedUtc = Baseline, SnapshotSha256 = Hash
        };
        var backup = CloudBackup.FromManifest("s", "m", Hash, manifest);
        var choice = new Bookmark_App.ViewModels.SyncChoiceViewModel(null!);
        choice.ShowBackup(backup, null);
        Assert.Equal("Laptop (abc)", choice.CloudSaveDevice);
        Assert.Equal("Never", choice.LastSyncedText);
        Assert.Equal("Not recorded", choice.LastLocalChangeText);
        var updated = backup with { DeviceName = "Desktop", DeviceId = "123456789", CreatedUtc = Baseline.AddHours(1) };
        choice.ShowBackup(updated, Baseline, Baseline.AddHours(1));
        Assert.Equal(Baseline.AddHours(1).ToLocalTime().ToString("g"), choice.LastLocalChangeText);
        Assert.Equal("Desktop (12345678)", choice.CloudSaveDevice);
        Assert.Equal(Baseline.ToLocalTime().ToString("g"), choice.LastSyncedText);
        Assert.Equal(updated.CreatedUtc.ToLocalTime().ToString("g"), choice.CloudLastSaved);
    }

    [Fact]
    public async Task DownloadMustMatchTheSelectedBackupBeforeRestore()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            await System.IO.File.WriteAllTextAsync(path, "selected");
            var hash = await ManifestService.ComputeSha256Async(path);
            var backup = new CloudBackup("s", "m", hash, "remote", Baseline);
            await backup.VerifySnapshotAsync(path);
            await System.IO.File.WriteAllTextAsync(path, "changed");
            await Assert.ThrowsAsync<System.IO.InvalidDataException>(() => backup.VerifySnapshotAsync(path));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Fact]
    public void RejectsMismatchedOrIncompleteMetadata()
    {
        var manifest = new SyncManifest { DeviceId = "local", SnapshotCreatedUtc = Baseline, SnapshotSha256 = Hash };
        Assert.Throws<InvalidDataException>(() => CloudBackup.FromManifest("s", "m", new string('B', 64), manifest));
        Assert.Equal(Hash, CloudBackup.FromManifest("s", "m", Hash.ToLowerInvariant(), manifest).Hash);
        manifest.SnapshotCreatedUtc = default;
        Assert.Throws<InvalidDataException>(() => CloudBackup.FromManifest("s", "m", Hash, manifest));
    }

    [Fact]
    public async Task EmptyDriveClearsCachedIdsWithoutPrompting()
    {
        var state = new SyncState { DriveManifestFileId = "old", DriveSnapshotFileId = "old" };
        Assert.True(await CloudBackup.CheckUploadAsync(state, () => Task.FromResult<CloudBackup?>(null),
            _ => throw new InvalidOperationException("Unexpected warning")));
        Assert.Null(state.DriveManifestFileId);
        Assert.Null(state.DriveSnapshotFileId);
    }

    [Fact]
    public async Task ChangedBackupInvalidatesPreviousApproval()
    {
        var first = new CloudBackup("s", "m", Hash, "remote", Baseline);
        var responses = new Queue<CloudBackup>([first, first with { Hash = new string('B', 64) }]);
        var state = new SyncState { DeviceId = "local" };
        await Assert.ThrowsAsync<IOException>(() => CloudBackup.CheckUploadAsync(state,
            () => Task.FromResult<CloudBackup?>(responses.Dequeue()), _ => Task.FromResult(true)));
        Assert.Null(state.DriveSnapshotFileId);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task OnlyApprovedConflictsAreRechecked(bool approve, int expectedReads)
    {
        var backup = new CloudBackup("s", "m", Hash, "remote", Baseline);
        var state = new SyncState { DeviceId = "local" };
        int reads = 0;
        var result = await CloudBackup.CheckUploadAsync(state,
            () => { reads++; return Task.FromResult<CloudBackup?>(backup); }, _ => Task.FromResult(approve));
        Assert.Equal(approve, result);
        Assert.Equal(expectedReads, reads);
        Assert.Equal(approve ? "s" : null, state.DriveSnapshotFileId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task ExitRejectsDifferentBackupRegardlessOfClock(int minutes)
    {
        var state = new SyncState { LastSyncedUtc = Baseline, LastSyncedSnapshotSha256 = Hash };
        var backup = new CloudBackup("s", "m", new string('B', 64), "remote", Baseline.AddMinutes(minutes));
        int uploads = 0;
        using var scheduler = new SyncDebounceScheduler(
            _ => { uploads++; return Task.CompletedTask; },
            _ => CloudBackup.CheckUploadAsync(state, () => Task.FromResult<CloudBackup?>(backup)));

        var exit = await ExitSync.RunAsync(scheduler.SyncNowAsync, new TaskCompletionSource<bool>().Task,
            TimeSpan.FromSeconds(2));
        Assert.False(exit);
        Assert.Equal(0, uploads);
    }

    [Fact]
    public async Task UnattendedUploadAcceptsEmptyDriveAndKnownSnapshotOnly()
    {
        var state = new SyncState { DeviceId = "local" };
        CloudBackup? backup = null;
        Task<bool> Check() => CloudBackup.CheckUploadAsync(state, () => Task.FromResult(backup));
        Assert.True(await Check());
        backup = new CloudBackup("s", "m", Hash, "local", Baseline);
        Assert.False(await Check());
        state.LastSyncedSnapshotSha256 = Hash.ToLowerInvariant();
        Assert.True(await Check());
        Assert.Equal("s", state.DriveSnapshotFileId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExitWaitsForBackgroundCheckAndHonorsRefusal(bool debounce)
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var decision = new TaskCompletionSource<bool>();
        int uploads = 0;
        int checks = 0;
        using var scheduler = new SyncDebounceScheduler(
            _ => { uploads++; return Task.CompletedTask; },
            _ => { checks++; started.TrySetResult(true); return decision.Task; },
            TimeSpan.FromMilliseconds(debounce ? 10 : 5000),
            TimeSpan.FromMilliseconds(debounce ? 5000 : 10));
        scheduler.NotifyDbChanged();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        var exit = ExitSync.RunAsync(scheduler.SyncNowAsync, new TaskCompletionSource<bool>().Task,
            TimeSpan.FromSeconds(2));
        Assert.False(exit.IsCompleted);
        decision.SetResult(false);
        Assert.False(await exit);
        Assert.Equal(1, checks);
        Assert.Equal(0, uploads);
    }

    [Fact]
    public async Task DeclinedCheckBlocksOverlappingUploadsAndAllowsRetry()
    {
        int uploads = 0;
        using var scheduler = new SyncDebounceScheduler(_ => { uploads++; return Task.CompletedTask; }, _ => Task.FromResult(false));
        var decision = new TaskCompletionSource<bool>();
        var pending = scheduler.RequestUploadAsync(() => decision.Task);
        scheduler.NotifyDbChanged();
        Assert.False(await scheduler.RequestUploadAsync(() => Task.FromResult(true)));
        decision.SetResult(false);
        Assert.False(await pending);
        Assert.Equal(0, uploads);
        Assert.True(await scheduler.RequestUploadAsync(() => Task.FromResult(true)));
        Assert.Equal(1, uploads);
    }
}
