using Bookmark_App.Models;
using System.IO;

namespace Bookmark_App.CloudSync;

internal sealed record CloudBackup(string SnapshotId, string ManifestId, string Hash,
    string DeviceId, DateTime CreatedUtc, string DeviceName = "")
{
    internal static CloudBackup FromManifest(string snapshotId, string manifestId,
        string? driveHash, SyncManifest manifest)
    {
        if (manifest.ManifestVersion != 1 || manifest.SchemaVersion != 1 ||
            manifest.SnapshotSha256 is not { Length: 64 } hash || !hash.All(Uri.IsHexDigit) ||
            manifest.SnapshotCreatedUtc == default || manifest.SnapshotCreatedUtc.Kind == DateTimeKind.Unspecified ||
            string.IsNullOrWhiteSpace(manifest.DeviceId))
            throw new InvalidDataException("The cloud backup has invalid or unsupported metadata.");

        if (!string.IsNullOrEmpty(driveHash) && !string.Equals(hash, driveHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The cloud backup is incomplete or still being updated.");

        return new(snapshotId, manifestId, hash, manifest.DeviceId, manifest.SnapshotCreatedUtc.ToUniversalTime(), manifest.DeviceName);
    }

    internal static async Task<bool> CheckUploadAsync(SyncState state, Func<Task<CloudBackup?>> read,
        Func<CloudBackup, Task<bool>>? confirm = null)
    {
        var backup = await read();
        // An unattended upload requires a known common snapshot, even if clocks disagree.
        if (backup != null && confirm == null && !backup.MatchesBaseline(state))
            return false;

        if (backup != null && confirm != null && backup.NeedsConfirmation(state))
        {
            if (!await confirm(backup))
                return false;

            if (backup != await read())
                throw new IOException("The cloud backup changed while you were deciding. Please try again.");
        }

        // Do not reuse stale file IDs after switching accounts or removing a backup.
        state.DriveManifestFileId = backup?.ManifestId;
        state.DriveSnapshotFileId = backup?.SnapshotId;
        return true;
    }

    internal bool MatchesBaseline(SyncState local) =>
        string.Equals(Hash, local.LastSyncedSnapshotSha256, StringComparison.OrdinalIgnoreCase);

    internal async Task VerifySnapshotAsync(string path)
    {
        var actual = await ManifestService.ComputeSha256Async(path);
        if (!string.Equals(actual, Hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The downloaded snapshot differs from the cloud backup. Please try again.");
    }

    internal bool NeedsConfirmation(SyncState local)
    {
        // The last shared snapshot is a stronger signal than either device's clock.
        if (MatchesBaseline(local))
            return false;

        if ((local.RestoredSnapshotCreatedUtc ?? local.LastSyncedUtc) is { } lastSync)
            return CreatedUtc >= lastSync.ToUniversalTime();

        // Without a baseline, a previous upload from this installation is familiar.
        return !string.Equals(DeviceId, local.DeviceId, StringComparison.OrdinalIgnoreCase);
    }
}
