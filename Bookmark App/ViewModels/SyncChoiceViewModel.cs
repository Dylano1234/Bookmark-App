using Bookmark_App.CloudSync;
using System.IO;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;
using System.Windows.Input;

namespace Bookmark_App.ViewModels
{
    public partial class SyncChoiceViewModel : ObservableObject
    {
        public MainViewModel MainViewModel { get; }

        [ObservableProperty] private string lastSyncedText = "Never";
        [ObservableProperty] private string lastLocalChangeText = "Not recorded";
        private string _CloudLastSaved;
        public string CloudLastSaved
        {
            get => _CloudLastSaved;
            set => SetProperty(ref _CloudLastSaved, value);
        }
        private string _CloudSaveDevice;
        public string CloudSaveDevice
        {
            get => _CloudSaveDevice;
            set => SetProperty(ref _CloudSaveDevice, value);
        }
        public ICommand KeepLocalCommand { get; }
        public IAsyncRelayCommand GetCloudCommand { get; }
        public SyncChoiceViewModel(MainViewModel mainViewModel)
        {
            MainViewModel = mainViewModel;
            KeepLocalCommand = new AsyncRelayCommand(KeepLocal);
            GetCloudCommand = new AsyncRelayCommand(GetCloud);
        }
        private CloudBackup? _backup;

        internal void ShowBackup(CloudBackup backup, DateTime? lastSynced, DateTime? lastLocalChange = null)
        {
            _backup = backup;
            LastLocalChangeText = lastLocalChange?.ToLocalTime().ToString("g") ?? "Not recorded";
            LastSyncedText = lastSynced?.ToLocalTime().ToString("g") ?? "Never";
            CloudLastSaved = backup.CreatedUtc.ToLocalTime().ToString("g");
            CloudSaveDevice = $"{backup.DeviceName} ({backup.DeviceId[..Math.Min(8, backup.DeviceId.Length)]})";
        }

        private async Task KeepLocal()
        {
            var result = await AppDialog.ShowAsync(
                    "Both copies will stay as they are. Automatic sync will remain paused until you upload your local data manually.",
                    "Keep local data?", MessageBoxImage.Warning, new DialogAction("Keep local"));

            if (!result)
            {
                return;
            }
            SyncCoordinator.AutoSyncEnabled = false;
            SyncStateManager.Current.IsAutoSyncEnabled = false;
            SyncStateManager.Save();
            MainViewModel.IsSyncChoiceViewOpen = false;

        }
        private async Task GetCloud()
        {
            var result = await AppDialog.ShowAsync(
                    "Downloading the cloud backup will overwrite your local data, including any unsaved edits.",
                    "Download cloud backup?", MessageBoxImage.Warning, new DialogAction("Download", Destructive: true));

            if (!result)
            {
                return;
            }
            try
            {
                MainViewModel.ReportSyncActivity("Checking cloud backup");
                var provider = new GoogleDriveSyncProvider(MainViewModel._drive);
                var latest = await provider.ReadBackupAsync(CancellationToken.None)
                    ?? throw new IOException("The cloud backup is no longer available.");
                if (latest != _backup)
                {
                    MainViewModel.ShowConflict(latest);
                    AppDialog.Show("The cloud backup changed. Review the updated details before choosing again.",
                        "Cloud backup changed", MessageBoxImage.Warning);
                    return;
                }

                await MainViewModel.RestoreCloudAsync(provider, latest, overwriteLocal: true);
                MainViewModel.IsSyncChoiceViewOpen = false;
            }
            catch (Exception ex)
            {
                AppDialog.Show(ex.Message, "Could not restore cloud backup", MessageBoxImage.Error);
            }
            finally
            {
                MainViewModel.ReportSyncActivity(null);
            }
        }
    }
}
