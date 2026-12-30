using Bookmark_App.CloudSync;

namespace Bookmark_App.Tests;

public class SyncDebounceSchedulerTests
{
    [Fact]
    public async Task ApprovedUploadStaysBusyUntilTransferFinishes()
    {
        var transfer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var scheduler = new SyncDebounceScheduler(_ => transfer.Task, _ => Task.FromResult(true));
        var finished = 0;
        scheduler.UploadFinished += () => finished++;

        var upload = scheduler.RequestUploadAsync(() => Task.FromResult(true));
        Assert.Equal(0, finished);
        transfer.SetResult();
        Assert.True(await upload);
        Assert.Equal(1, finished);
    }

    [Fact]
    public async Task CancellationBetweenApprovalAndTransferClearsBusyState()
    {
        using var cancellation = new CancellationTokenSource();
        using var scheduler = new SyncDebounceScheduler(_ => throw new InvalidOperationException(), _ =>
        {
            cancellation.Cancel();
            return Task.FromResult(true);
        });
        var finished = false;
        scheduler.UploadFinished += () => finished = true;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scheduler.SyncNowAsync(cancellation.Token));
        Assert.True(finished);
        Assert.False(scheduler.IsSyncInProgress);
    }

    [Fact]
    public async Task DebounceProgress_UsesMaxWaitRemainingWhenItIsSooner()
    {
        using var scheduler = new SyncDebounceScheduler(
            _ => Task.CompletedTask,
            _ => Task.FromResult(true),
            debounceDelay: TimeSpan.FromSeconds(2),
            maxWait: TimeSpan.FromSeconds(3));
        scheduler.NotifyDbChanged();
        await Task.Delay(TimeSpan.FromMilliseconds(1500));

        var progressReceived = new TaskCompletionSource<(double Progress, long Version)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var clearedReceived = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        scheduler.DebounceProgressChanged += (progress, version) =>
        {
            if (progress.HasValue)
            {
                progressReceived.TrySetResult((progress.Value, version));
            }
            else
            {
                clearedReceived.TrySetResult(version);
            }
        };

        scheduler.NotifyDbChanged();
        var progress = await progressReceived.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.InRange(progress.Progress, 0.25, 0.5);
        await scheduler.SyncNowAsync();
        var clearVersion = await clearedReceived.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.True(clearVersion > progress.Version);
    }
}
