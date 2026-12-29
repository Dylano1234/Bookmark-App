using Bookmark_App.CloudSync;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using System.Windows;

namespace Bookmark_App.ViewModels;

public partial class MainViewModel
{
    public IAsyncRelayCommand DownloadCommand { get; }
    public bool SyncIdle => SyncActivityText == null;
    public string SyncedBackupText => SyncStateManager.Current.SyncedBackupCreatedUtc is { } time
        ? $"{time.ToLocalTime():g} · {SyncStateManager.Current.SyncedBackupDevice}"
        : "Not recorded";
    public string DeviceName => Environment.MachineName;
    public string LocalChangeText => SyncStateManager.Current.LastLocalChangeUtc?.ToLocalTime().ToString("g") ?? "Not recorded";
    public string LocalStateText => SyncStateManager.Current.IsLocalDirty ? "Local changes pending" : "No pending changes";
    public string AutomaticSyncText => SyncStateManager.Current.IsAutoSyncEnabled ? "Enabled" : "Paused";

    private async Task DownloadNow()
    {
        if (!IsLoggedIn || _drive == null || _syncScheduler is not { } scheduler ||
            SyncActivityText != null || InitializeCommand.IsRunning || SignInCommand.IsRunning ||
            SignOutCommand.IsRunning || SyncNowCommand.IsRunning || IsSyncChoiceViewOpen ||
            !IsSettingsViewOpen || !FlushProgress()) return;

        var provider = new GoogleDriveSyncProvider(_drive);
        var started = false;
        try
        {
            await scheduler.RequestDownloadAsync(async () =>
            {
                started = true;
                ReportSyncActivity("Checking cloud backup");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var backup = await provider.ReadBackupAsync(timeout.Token)
                    ?? throw new IOException("No cloud backup was found. Your local data has not changed.");
                var state = SyncStateManager.Current;
                var changed = state.LastLocalChangeUtc;
                var warning = state.IsLocalDirty ? "Local changes have not been uploaded. " : "";
                if (backup.CreatedUtc < changed || backup.CreatedUtc < state.SyncedBackupCreatedUtc)
                    warning += "The backup may be older than your local data. ";
                var device = string.IsNullOrWhiteSpace(backup.DeviceName) ? backup.DeviceId : backup.DeviceName;
                if (!await AppDialog.ShowAsync(
                    $"Backup created {backup.CreatedUtc.ToLocalTime():g} on {device}.\n\n{warning}Downloading overwrites all local lists and items and resumes automatic sync. The previous database will be kept as bookmark.old.db.",
                    "Download cloud backup?", MessageBoxImage.Warning, new DialogAction("Download", Destructive: true)))
                    return;

                using var recheck = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                if (await provider.ReadBackupAsync(recheck.Token) != backup || changed != SyncStateManager.Current.LastLocalChangeUtc)
                    throw new IOException("The backup or local data changed. Review the latest copy and try again.");

                await RestoreCloudAsync(provider, backup, overwriteLocal: true);
                AppDialog.Show("Your lists were restored from Google Drive.", "Download complete", MessageBoxImage.Information);
            });
        }
        catch (Exception ex)
        {
            AppDialog.Show(ex.Message, "Could not restore cloud backup", MessageBoxImage.Error);
        }
        finally
        {
            if (started)
            {
                ReportSyncActivity(null);
                if (SyncCoordinator.AutoSyncEnabled && SyncStateManager.Current.IsLocalDirty)
                    scheduler.NotifyDbChanged();
            }
        }
    }
}
