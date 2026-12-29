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

        private string _LocalLastSaved;
        public string LocalLastSaved
        {
            get => _LocalLastSaved;
            set => SetProperty(ref _LocalLastSaved, value);
        }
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

        internal void ShowBackup(CloudBackup backup, DateTime? lastSynced)
        {
            _backup = backup;
            LocalLastSaved = lastSynced?.ToLocalTime().ToString("g") ?? "Never";
            CloudLastSaved = backup.CreatedUtc.ToLocalTime().ToString("g");
            CloudSaveDevice = $"{backup.DeviceName} ({backup.DeviceId[..Math.Min(8, backup.DeviceId.Length)]})";
        }

        private async Task KeepLocal()
        {
            var result = await AppDialog.ShowAsync(
                    "Are you sure you want to keep using this local data?\nDoing so will temporarily disable the automatic cloud sync until you upload your data manually. If you upload this local data to the cloud, the data stored on the cloud will be gone forever.",
                    "Keep local data", MessageBoxImage.Warning, DialogAction.Confirm);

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
                    "Are you sure you want to overwrite your local data?\nYour local data will be gone forever.",
                    "Download cloud data", MessageBoxImage.Warning, DialogAction.Destructive);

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
