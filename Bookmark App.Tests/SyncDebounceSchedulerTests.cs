using Bookmark_App.CloudSync;

namespace Bookmark_App.Tests;

public class SyncDebounceSchedulerTests
{
    [Fact]
    public async Task DebounceProgress_UsesMaxWaitRemainingWhenItIsSooner()
    {
        using var scheduler = new SyncDebounceScheduler(
            _ => Task.CompletedTask,
            debounceDelay: TimeSpan.FromSeconds(2),
            maxWait: TimeSpan.FromSeconds(3));
        scheduler.NotifyDbChanged();
        await Task.Delay(TimeSpan.FromMilliseconds(1500));

        var progressReceived = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        scheduler.DebounceProgressChanged += progress =>
        {
            if (progress.HasValue)
            {
                progressReceived.TrySetResult(progress.Value);
            }
        };

        scheduler.NotifyDbChanged();
        var progress = await progressReceived.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.InRange(progress, 0.25, 0.5);
        await scheduler.SyncNowAsync();
    }
}
