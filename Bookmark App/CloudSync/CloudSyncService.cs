using Bookmark_App.DataAccess;
using Google.Apis.Drive.v3;
using System.IO;
using System.Windows;

namespace Bookmark_App.CloudSync
{
    public sealed class CloudSyncService
    {
        private readonly DriveService _drive;

        public event Action<string?>? SyncActivityChanged;

        public CloudSyncService(DriveService drive)
        {
            _drive = drive;
        }

        public async Task UploadCurrentDbAsync(CancellationToken ct)
        {
            try
            {
                SyncActivityChanged?.Invoke("Uploading...");

                // 1) Create snapshot
                var snapshotChange = SyncStateManager.Current.LastLocalChangeUtc;
                await DatabaseSnapshotService.CreateSnapshotAsync(ct);

                if (!System.IO.File.Exists(AppDataConfig.SnapshotPath))
                    throw new InvalidOperationException($"Snapshot did not get created at: {AppDataConfig.SnapshotPath}");

                // 2) Create + write manifest
                var state = SyncStateStore.LoadOrCreate();
                var appVersion = typeof(CloudSyncService).Assembly.GetName().Version?.ToString(3)
                    ?? throw new InvalidOperationException("Application version is not available.");

                var manifest = await ManifestService.CreateManifestForSnapshotAsync(
                    AppDataConfig.SnapshotPath,
                    deviceId: state.DeviceId,
                    schemaVersion: 1,
                    appVersion: appVersion,
                    ct: ct);

                await ManifestService.WriteManifestAsync(AppDataConfig.ManifestFilePath, manifest, ct);

                // 3) Upload snapshot + manifest
                var provider = new GoogleDriveSyncProvider(_drive);
                await provider.UploadSnapshotAndManifestAsync(
                    AppDataConfig.SnapshotPath,
                    AppDataConfig.ManifestFilePath,
                    ct,
                    stage => SyncActivityChanged?.Invoke(stage));

                // 4) Update local sync state
                var newState = SyncStateStore.LoadOrCreate();
                newState.LastSyncedSnapshotSha256 = manifest.SnapshotSha256;
                newState.SyncedBackupCreatedUtc = manifest.SnapshotCreatedUtc;
                newState.SyncedBackupDevice = manifest.DeviceName;
                newState.LastSyncedUtc = DateTime.UtcNow;
                newState.RestoredSnapshotCreatedUtc = null;
                // Edits made while uploading still need another sync.
                if (newState.LastLocalChangeUtc == snapshotChange)
                    newState.IsLocalDirty = false;
                SyncStateStore.Save(newState);
                SyncStateManager.Reload();

                // 5) Cleanup local outgoing files (optional)
                //SafeDelete(AppDataConfig.SnapshotPath);
                //SafeDelete(AppDataConfig.ManifestFilePath);
            }
            catch (Exception ex) when (ct.IsCancellationRequested)
            {
                throw new OperationCanceledException("Cancelled", ex, ct);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.ToString());
                // An exit sync may already own the dialog. Queue the error before unwinding.
                AppDialog.Show(ex.Message, "Sync error", MessageBoxImage.Error);
                throw;
            }
            finally
            {
                SyncActivityChanged?.Invoke(null);
            }
        }

        private static void SafeDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { /* ignore */ }
        }
    }
}
