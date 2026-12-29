namespace Bookmark_App.CloudSync;

internal static class ExitSync
{
    // True means the upload finished or the user explicitly chose Exit Now.
    internal static async Task<bool> RunAsync(Func<CancellationToken, Task> upload,
        Task<bool> choice, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            var sync = upload(cts.Token);
            await Task.WhenAny(sync, choice).WaitAsync(cts.Token);
            if (choice.IsCompleted)
            {
                cts.Cancel();
                return await choice;
            }

            await sync;
            return !cts.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            // CloudSyncService queues the error for display after this dialog closes.
            System.Diagnostics.Debug.WriteLine(ex);
            return false;
        }
    }
}
