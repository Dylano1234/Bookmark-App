using Google.Apis.Drive.v3;
using Google.Apis.Upload;
using Google.Apis.Download;
using Bookmark_App.Models;
using System.Text.Json;
using System.IO;
using System.Net.Http;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace Bookmark_App.CloudSync
{
    public sealed class GoogleDriveSyncProvider
    {
        private readonly DriveService _drive;
        private static readonly SemaphoreSlim _syncMutex = new(1, 1);

        private const string SnapshotFileName = "bookmark.snapshot.db";
        private const string ManifestFileName = "bookmark.manifest.json";

        public GoogleDriveSyncProvider(DriveService drive)
        {
            _drive = drive ?? throw new ArgumentNullException(nameof(drive));
        }

        // Inspect the signed-in account directly. Cached IDs and downloaded files can
        // belong to a previous account or a backup that has since been deleted.
        internal async Task<CloudBackup?> ReadBackupAsync(CancellationToken ct)
        {
            var files = new List<DriveFile>();
            var request = _drive.Files.List();
            request.Spaces = "appDataFolder";
            request.Q = $"trashed=false and (name='{SnapshotFileName}' or name='{ManifestFileName}')";
            request.Fields = "nextPageToken,incompleteSearch,files(id,name,sha256Checksum)";
            do
            {
                var page = await request.ExecuteAsync(ct);
                if (page.IncompleteSearch == true || page.Files == null)
                    throw new IOException("Google Drive could not verify the cloud backup.");
                files.AddRange(page.Files);
                request.PageToken = page.NextPageToken;
            } while (!string.IsNullOrEmpty(request.PageToken));

            if (files.Count == 0)
                return null;

            var snapshot = files.Find(f => f.Name == SnapshotFileName);
            var manifest = files.Find(f => f.Name == ManifestFileName);
            if (files.Count != 2 || string.IsNullOrEmpty(snapshot?.Id) || string.IsNullOrEmpty(manifest?.Id))
                throw new InvalidDataException("Google Drive has incomplete or duplicate backup files.");

            using var buffer = new MemoryStream();
            var download = await _drive.Files.Get(manifest.Id).DownloadAsync(buffer, ct);
            if (download.Status != DownloadStatus.Completed)
                throw new IOException("Could not read the cloud backup metadata.", download.Exception);
            buffer.Position = 0;
            var metadata = await JsonSerializer.DeserializeAsync<SyncManifest>(buffer, cancellationToken: ct)
                ?? throw new InvalidDataException("The cloud backup metadata is empty.");
            return CloudBackup.FromManifest(snapshot.Id, manifest.Id, snapshot.Sha256Checksum, metadata);
        }

        public async Task UploadSnapshotAndManifestAsync(
            string localSnapshotPath,
            string localManifestPath,
            CancellationToken ct = default,
            Action<string>? activityChanged = null)
        {

            if (!File.Exists(localSnapshotPath))
                throw new FileNotFoundException("Snapshot file not found.", localSnapshotPath);
            if (!File.Exists(localManifestPath))
                throw new FileNotFoundException("Manifest file not found.", localManifestPath);

            var folderId = "appDataFolder";
            await _syncMutex.WaitAsync(ct);
            try
            {
                var state = SyncStateStore.LoadOrCreate();
                // Upload/update snapshot
                state.DriveSnapshotFileId = await UpsertFileAsync(
                    folderId,
                    driveFileId: state.DriveSnapshotFileId,
                    desiredName: Path.GetFileName(localSnapshotPath),
                    mimeType: "application/octet-stream",
                    localPath: localSnapshotPath,
                    stage: "Uploading...",
                    activityChanged: activityChanged,
                    ct: ct);

                // Upload/update manifest
                state.DriveManifestFileId = await UpsertFileAsync(
                    folderId,
                    driveFileId: state.DriveManifestFileId,
                    desiredName: Path.GetFileName(localManifestPath),
                    mimeType: "application/json",
                    localPath: localManifestPath,
                    stage: "Uploading...",
                    activityChanged: activityChanged,
                    ct: ct);
                var latest = SyncStateStore.LoadOrCreate();
                latest.DriveSnapshotFileId = state.DriveSnapshotFileId;
                latest.DriveManifestFileId = state.DriveManifestFileId;
                SyncStateStore.Save(latest);
                SyncStateManager.Reload();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && IsNetworkError(ex))
            {
                throw new IOException("Cloud sync failed. Please check your internet connection.", ex);
            }
            finally { _syncMutex.Release(); }

        }

        /// <summary>
        /// Downloads manifest only (small) to destination path.
        /// Returns the Drive file metadata (incl. modifiedTime) if available.
        /// </summary>
        public async Task<DriveFile?> DownloadManifestAsync(
            string destinationPath,
            CancellationToken ct = default,
            Action<string>? activityChanged = null,
            string activityText = "Downloading...")
        {
            activityChanged?.Invoke(activityText);
            var state = SyncStateStore.LoadOrCreate();
            if (string.IsNullOrWhiteSpace(state.DriveManifestFileId))
            {
                // Try to find the manifest file in the sync folder
                var folderId = "appDataFolder";
                state.DriveManifestFileId = await TryFindFileIdInFolderAsync(folderId, ManifestFileName, ct);
                
                if (string.IsNullOrWhiteSpace(state.DriveManifestFileId))
                    return null;
                
                SyncStateStore.Save(state);
            }

            return await DownloadFileByIdAsync(
                state.DriveManifestFileId!,
                destinationPath,
                ct,
                activityChanged,
                activityText);
        }

        /// <summary>
        /// Downloads snapshot (big) to destination path.
        /// Returns the Drive file metadata (incl. modifiedTime) if available.
        /// </summary>
        public async Task<DriveFile?> DownloadSnapshotAsync(
            string destinationPath,
            CancellationToken ct = default,
            Action<string>? activityChanged = null)
        {
            activityChanged?.Invoke("Downloading...");
            var state = SyncStateStore.LoadOrCreate();
            if (string.IsNullOrWhiteSpace(state.DriveSnapshotFileId))
            {
                // Try to find the snapshot file in the sync folder
                var folderId = "appDataFolder";
                state.DriveSnapshotFileId = await TryFindFileIdInFolderAsync(folderId, SnapshotFileName, ct);
                
                if (string.IsNullOrWhiteSpace(state.DriveSnapshotFileId))
                    return null;
                
                SyncStateStore.Save(state);
            }

            return await DownloadFileByIdAsync(
                state.DriveSnapshotFileId!,
                destinationPath,
                ct,
                activityChanged,
                "Downloading...");
        }

        internal async Task DownloadVerifiedAsync(CloudBackup backup, string path)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await DownloadFileByIdAsync(backup.SnapshotId, path, timeout.Token, null, "Downloading...");
            await backup.VerifySnapshotAsync(path);
        }

        // ---------- Helpers ----------
        private static async Task<FileStream> OpenReadWithRetryAsync(string path, CancellationToken ct)
        {
            const int attempts = 200;   // ~10s total
            const int delayMs = 50;

            for (int i = 1; i <= attempts; i++)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    return new FileStream(
                        path,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete,
                        bufferSize: 1024 * 1024,
                        useAsync: true);
                }
                catch (IOException) when (i < attempts)
                {
                    await Task.Delay(delayMs, ct);
                }
            }

            throw new IOException($"Could not open file for upload after {attempts} attempts: {path}");
        }

        private async Task<string> UpsertFileAsync(
            string folderId,
            string? driveFileId,
            string desiredName,
            string mimeType,
            string localPath,
            string stage,
            Action<string>? activityChanged,
            CancellationToken ct)
        {
            try
            {
                // Only update IDs verified by the backup check. A missing ID means create.
                await using var stream = await OpenReadWithRetryAsync(localPath, ct);
                activityChanged?.Invoke(stage);

                if (string.IsNullOrWhiteSpace(driveFileId))
                {
                    var meta = new DriveFile
                    {
                        Name = desiredName,
                        Parents = new[] { folderId }
                    };

                    var create = _drive.Files.Create(meta, stream, mimeType);
                    create.Fields = "id";

                    var progress = await create.UploadAsync(ct).ConfigureAwait(false);
                    if (progress.Status != UploadStatus.Completed)
                    {
                        // If cancellation was requested, propagate cancellation instead of an error
                        if (ct.IsCancellationRequested)
                            throw new OperationCanceledException(ct);

                        throw new IOException($"Drive create failed: {progress.Status}", progress.Exception);
                    }

                    var id = create.ResponseBody?.Id;
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        // If cancellation was requested, propagate cancellation instead of an error
                        if (ct.IsCancellationRequested)
                            throw new OperationCanceledException(ct);

                        throw new InvalidOperationException("Drive create returned no file id.");
                    }

                    return id;
                }
                else
                {
                    var meta = new DriveFile
                    {
                        Name = desiredName
                    };

                    var update = _drive.Files.Update(meta, driveFileId, stream, mimeType);
                    update.Fields = "id";

                    var progress = await update.UploadAsync(ct).ConfigureAwait(false);
                    if (progress.Status != UploadStatus.Completed)
                    {
                        // If cancellation was requested, propagate cancellation instead of an error
                        if (ct.IsCancellationRequested)
                            throw new OperationCanceledException(ct);

                        throw new IOException($"Drive update failed: {progress.Status}", progress.Exception);
                    }

                    // Prefer the response body id if present (should match), otherwise return the known id
                    return update.ResponseBody?.Id ?? driveFileId;
                }
            }
            catch (OperationCanceledException)
            {
                // IMPORTANT: never wrap cancellation
                throw;
            }
            catch (Exception ex) when (ct.IsCancellationRequested)
            {
                // Cancellation happened but bubbled as Http/IO/etc.
                throw new OperationCanceledException("Cancelled", ex, ct);
            }
            catch (Exception ex)
            {
                // Real failure
                throw new IOException($"Drive file operation failed: {ex.Message}", ex);
            }
        }

        private async Task<string?> TryFindFileIdInFolderAsync(string folderId, string fileName, CancellationToken ct)
        {
            var list = _drive.Files.List();

            // When searching appDataFolder, the standard query should work
            // But add trashed=false explicitly to ensure it's excluded
            if (folderId == "appDataFolder")
            {
                list.Q = $"name='{fileName}' and trashed=false";
                list.Spaces = "appDataFolder"; // Explicitly scope to appDataFolder
            }

            list.Fields = "files(id,name)";
            var result = await list.ExecuteAsync(ct);
            return result.Files?.FirstOrDefault()?.Id;
        }

        private async Task<DriveFile?> DownloadFileByIdAsync(
            string fileId,
            string destinationPath,
            CancellationToken ct,
            Action<string>? activityChanged,
            string activityText)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);

            // Fetch metadata (nice for modifiedTime display)
            var metaReq = _drive.Files.Get(fileId);
            metaReq.Fields = "id,name,modifiedTime,size";
            var meta = await metaReq.ExecuteAsync(ct);

            // Download content
            var getReq = _drive.Files.Get(fileId);
            await using var fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await getReq.DownloadAsync(fs, ct);

            return meta;
        }
        private static bool IsNetworkError(Exception ex)
        {
            return ex is HttpRequestException
                || ex is TaskCanceledException
                || ex is TimeoutException
                || ex is IOException
                || (ex.InnerException != null && IsNetworkError(ex.InnerException));
        }
    }
}
