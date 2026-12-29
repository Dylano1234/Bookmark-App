using Bookmark_App.CloudSync;

namespace Bookmark_App.Tests;

public class ExitSyncTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothButtonsStopUploadButOnlyExitNowCloses(bool exitNow)
    {
        var choice = new TaskCompletionSource<bool>();
        CancellationToken token = default;
        var result = ExitSync.RunAsync(ct =>
        {
            token = ct;
            return Task.Delay(Timeout.Infinite, ct);
        }, choice.Task, TimeSpan.FromSeconds(15));

        Assert.False(result.IsCompleted);
        choice.SetResult(exitNow);
        Assert.Equal(exitNow, await result);
        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public async Task SuccessfulUploadClosesWithoutAButtonClick()
    {
        Assert.True(await ExitSync.RunAsync(_ => Task.CompletedTask,
            new TaskCompletionSource<bool>().Task, TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public async Task FailedUploadKeepsWindowOpen()
    {
        Assert.False(await ExitSync.RunAsync(_ => Task.FromException(new IOException()),
            new TaskCompletionSource<bool>().Task, TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public async Task TimeoutKeepsWindowOpenEvenWhenUploadIgnoresCancellation()
    {
        var pending = new TaskCompletionSource<bool>().Task;
        Assert.False(await ExitSync.RunAsync(_ => pending, pending, TimeSpan.FromMilliseconds(20))
            .WaitAsync(TimeSpan.FromSeconds(3)));
    }
}
