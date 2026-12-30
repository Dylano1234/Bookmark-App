using System.Windows;

namespace Bookmark_App;

internal sealed record DialogAction(string Accept, string Cancel = "Cancel", bool Destructive = false)
{
    internal static readonly DialogAction ExitSync = new("Exit now");
    internal static readonly DialogAction Discard = new("Discard changes", "Keep editing", true);
}

internal static class AppDialog
{
    internal delegate Task<bool> Presenter(string message, string title, MessageBoxImage image, DialogAction? action, string? releaseNotes);

    // Startup warnings can arrive before the main window has loaded.
    private static readonly TaskCompletionSource<Presenter> Host =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly SemaphoreSlim Gate = new(1, 1);

    internal static void Attach(Presenter show) =>
        Host.SetResult(show);

    internal const string ValidationTitle = "Validation Error";

    public static void ShowValidationErrors(string errors) =>
        Show("Please correct the following errors:\n" + errors.TrimEnd(), ValidationTitle, MessageBoxImage.Error);

    public static void Show(string message, string title, MessageBoxImage image) =>
        _ = ShowAsync(message, title, image);

    public static async Task<bool> ShowAsync(string message, string title, MessageBoxImage image, DialogAction? action = null, string? releaseNotes = null)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted)
            return false;

        await Gate.WaitAsync();
        try
        {
            var show = await Host.Task;
            return await dispatcher.InvokeAsync(() => show(message, title, image, action, releaseNotes)).Task.Unwrap();
        }
        finally
        {
            Gate.Release();
        }
    }
}
