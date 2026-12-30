using Bookmark_App.CloudSync;
using Bookmark_App.DataAccess;
using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Apis.Drive.v3;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Bookmark_App.ViewModels
{
    public enum SyncIndicatorState { UpToDate, PendingUpload, Paused }

    public partial class MainViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableObject currentViewModel;

        private readonly ListService _listService;
        private readonly ItemService _itemService;
        private readonly GenreService _genreService;
        public DriveService? _drive;
        private SyncDebounceScheduler? _syncScheduler;

        public ListCreationViewModel CreateListViewModel { get; }

        private bool _isLoggedIn;
        public bool IsLoggedIn
        {
            get => _isLoggedIn;
            set => SetProperty(ref _isLoggedIn, value);
        }

        private bool _isCreateListOpen;
        public bool IsCreateListOpen
        {
            get => _isCreateListOpen;
            set => SetProperty(ref _isCreateListOpen, value);
        }
        private bool _isListItemDetailViewOpen;
        public bool IsListItemDetailViewOpen
        {
            get => _isListItemDetailViewOpen;
            set => SetProperty(ref _isListItemDetailViewOpen, value);
        }
        private bool _isSyncChoiceViewOpen;
        public bool IsSyncChoiceViewOpen
        {
            get => _isSyncChoiceViewOpen;
            set => SetProperty(ref _isSyncChoiceViewOpen, value);
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SyncDisplayText), nameof(SyncStatusText))]
        private SyncIndicatorState syncIndicator;

        public string SyncStatusText => SyncIndicator switch
        {
            SyncIndicatorState.Paused => "Sync paused",
            SyncIndicatorState.PendingUpload => "Pending upload",
            _ => "Up to date"
        };

        public string LastSyncText => SyncStateManager.Current.LastSyncedUtc is { } time
            ? $"Last synced {time.ToLocalTime():g}"
            : "No sync recorded yet";

        private double? _syncDebounceProgress;
        private long _lastSyncDebounceProgressVersion;
        public double? SyncDebounceProgress
        {
            get => _syncDebounceProgress;
            set => SetProperty(ref _syncDebounceProgress, value);
        }

        private readonly System.Windows.Threading.DispatcherTimer _downloadActivityTimer = new()
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        private int _downloadDotCount = 1;

        private string? _syncActivityText;
        public string? SyncActivityText
        {
            get => _syncActivityText;
            set
            {
                if (SetProperty(ref _syncActivityText, value))
                {
                    OnPropertyChanged(nameof(SyncDisplayText));
                    OnPropertyChanged(nameof(IsTransferring));
                    OnPropertyChanged(nameof(SyncIdle));
                    if (IsTransferActivity(value))
                    {
                        _downloadDotCount = 1;
                        _downloadActivityTimer.Start();
                    }
                    else
                    {
                        _downloadActivityTimer.Stop();
                    }
                }
            }
        }

        private static bool IsTransferActivity(string? activity) =>
            activity is "Downloading..." or "Uploading...";

        public bool IsTransferring => IsTransferActivity(SyncActivityText);

        public string SyncDisplayText => IsTransferring
            ? $"{SyncActivityText![..^3]}{new string('.', _downloadDotCount)}"
            : SyncActivityText ?? SyncStatusText;

        public ListItemDetailViewModel ListItemDetailViewModel { get; }
        public SyncChoiceViewModel SyncChoiceViewModel { get; }
        public SettingsViewModel SettingsViewModel { get; }

        private bool _isSettingsViewOpen;
        public bool IsSettingsViewOpen
        {
            get => _isSettingsViewOpen;
            set
            {
                if (!SetProperty(ref _isSettingsViewOpen, value)) return;
                if (value) Track(new(Screen.Settings));
                else
                {
                    history.Dismiss(Screen.Settings);
                    if (CurrentViewModel is ListViewModel page) history.UpdatePage(page.Location);
                }
            }
        }

        public ICommand OpenSettingsViewCommand { get; }

        public ICommand OpenCreateListCommand { get; }
        public ICommand CloseCreateListCommand { get; }
        public ICommand OpenListItemDetailViewNewCommand { get; }
        public ICommand OpenListItemDetailViewCommand { get; }
        public ICommand CloseListItemDetailViewCommand { get; }
        public ICommand OpenListCommand { get; }
        public ICommand OpenHomeCommand { get; }
        public ICommand OpenUrlCommand { get; }
        public ICommand OpenEditListCommand { get; }
        public IAsyncRelayCommand InitializeCommand { get; }
        public IAsyncRelayCommand SignInCommand { get; }
        public IAsyncRelayCommand SignOutCommand { get; }
        public ICommand OpenSyncChoiceCommand { get; }
        public ICommand CloseSyncChoiceCommand { get; }
        public IAsyncRelayCommand SyncNowCommand { get; }

        public ObservableCollection<List> Lists { get; } = new();

        public MainViewModel()
        {
            IListRepository listRepo = new ListRepository();
            IItemRepository itemRepo = new ItemRepository();
            IGenreRepository genreRepo = new GenreRepository();

            _listService = new ListService(listRepo, itemRepo);
            _itemService = new ItemService(itemRepo);
            _genreService = new GenreService(genreRepo);

            LoadLists();

            CreateListViewModel = new ListCreationViewModel(this);
            ListItemDetailViewModel = new ListItemDetailViewModel(this, _itemService, _genreService);
            SyncChoiceViewModel = new SyncChoiceViewModel(this);
            SettingsViewModel = new SettingsViewModel(this);
            OpenSettingsViewCommand = new RelayCommand(() => IsSettingsViewOpen = true);

            OpenCreateListCommand = new RelayCommand(OpenCreateList);
            CloseCreateListCommand = new AsyncRelayCommand(async () =>
            {
                if (await ConfirmDiscardAsync()) CloseCreateList(false);
            });
            OpenListCommand = new RelayCommand<List>(OpenList);
            OpenHomeCommand = new RelayCommand(OpenHome);
            OpenUrlCommand = new RelayCommand<string>(OpenUrl);
            OpenListItemDetailViewNewCommand = new RelayCommand(() => OpenItemEditor(new ListItem(), isNew: true));
            OpenListItemDetailViewCommand = new RelayCommand<ListItem>(item => OpenItemEditor(item, isNew: false));
            CloseListItemDetailViewCommand = new AsyncRelayCommand(async () =>
            {
                if (await ConfirmDiscardAsync()) CloseListItemDetailView(false);
            });
            OpenEditListCommand = new RelayCommand<List>(OpenEditList);
            InitializeCommand = new AsyncRelayCommand(InitializeAsync);
            SignInCommand = new AsyncRelayCommand(SignInAsync);
            SignOutCommand = new AsyncRelayCommand(SignOutAsync);
            OpenSyncChoiceCommand = new RelayCommand(OpenSyncChoice);
            CloseSyncChoiceCommand = new RelayCommand(CloseSyncChoice);
            SyncNowCommand = new AsyncRelayCommand(SyncNow);
            DownloadCommand = new AsyncRelayCommand(DownloadNow);

            IsLoggedIn = GoogleDriveAuth.TokenDirHasTokens();

            SyncStateManager.Changed += () =>
            {
                Application.Current.Dispatcher.Invoke(UpdateSyncIndicator);
            };
            _downloadActivityTimer.Tick += (_, _) =>
            {
                _downloadDotCount = _downloadDotCount % 3 + 1;
                OnPropertyChanged(nameof(SyncDisplayText));
            };

            UpdateSyncIndicator();

            var settings = Bookmark_App.Settings.AppSettingsStore.Current;
            if (settings.RememberLastList && Lists.FirstOrDefault(l => l.id == settings.LastListId) is { } last)
                OpenList(last);
            else
                CurrentViewModel = new HomeViewModel(_listService);
        }

        public void LoadLists()
        {
            Lists.Clear();
            foreach (var l in _listService.GetAllLists())
                Lists.Add(l);
        }
        private void OpenCreateList()
        {
            CreateListViewModel.LoadLabels(new ListLabels());
            CreateListViewModel.IsNewList = true;
            CreateListViewModel.WindowTitle = "Create New List";
            CreateListViewModel.CurrentList = null;
            IsCreateListOpen = true;
            Track(new(Screen.ListEditor));
        }

        internal async Task<bool> DeleteListAsync(List list)
        {
            if (!FlushProgress()) return false;
            var count = CountListItems(list);
            if (!await AppDialog.ShowAsync(
                $"Deleting “{list.title}” will also delete {count} {(count == 1 ? "item" : "items")}. This cannot be undone.",
                "Delete list?", MessageBoxImage.Warning, new DialogAction("Delete list", Destructive: true)))
                return false;

            _listService.DeleteList(list);
            ForgetList(list.id);
            return true;
        }

        internal async Task DeleteSidebarListAsync(List list)
        {
            if (!await DeleteListAsync(list)) return;
            LoadLists();
            if (CurrentViewModel is ListViewModel page && page.CurrentList.id == list.id)
                OpenHome();
            else if (CurrentViewModel is HomeViewModel home)
                home.LoadLists();
        }

        internal async Task<bool> DeleteItemAsync(int listId, ListItem item, string? title)
        {
            if (!FlushProgress()) return false;
            if (!await AppDialog.ShowAsync(
                $"Delete “{title}” from this list? This cannot be undone.",
                "Delete item?", MessageBoxImage.Warning, new DialogAction("Delete", Destructive: true)))
                return false;

            _itemService.DeleteItem(item);
            ForgetItem(listId, item.id);
            return true;
        }

        internal int CountListItems(List list) =>
            _itemService.GetItemCount(list, null!, string.Empty, ItemStatus.All);

        internal Task<bool> ConfirmDiscardAsync()
        {
            var editor = IsListItemDetailViewOpen && ListItemDetailViewModel.HasUnsavedChanges ? "item"
                : IsCreateListOpen && CreateListViewModel.HasUnsavedChanges ? "list" : null;
            return editor == null ? Task.FromResult(true) : AppDialog.ShowAsync(
                $"You have unsaved changes to this {editor}.", "Discard changes?", MessageBoxImage.Warning, DialogAction.Discard);
        }

        internal void CloseCreateList(bool committed)
        {
            history.Dismiss(Screen.ListEditor, committed);
            IsCreateListOpen = false;
            if (committed)
            {
                LoadLists();
                if (currentViewModel is ListViewModel page && page.CurrentList.id == CreateListViewModel.CurrentList?.id)
                {
                    var updated = Lists.FirstOrDefault(l => l.id == page.CurrentList.id);
                    if (updated == null)
                        OpenHome();
                    else if (!ShowList(updated, page.Location))
                        OpenList(updated);
                }
            }
            if (currentViewModel is HomeViewModel homeVM)
            {
                homeVM.LoadLists();
            }
            CreateListViewModel.CurrentList = null;
            CreateListViewModel.CoverImageData = null;
            CreateListViewModel.CoverPreview = null;
            CreateListViewModel.ListTitle = string.Empty;
        }
        private void OpenList(List list)
        {
            if (list == null) return;
            ShowList(list);
        }
        internal bool FlushProgress() => currentViewModel is not ListViewModel list || list.FlushProgress();

        private void OpenHome()
        {
            if (!FlushProgress()) return;
            Track(new(Screen.Home));
            CurrentViewModel = new HomeViewModel(_listService);
        }
        private void OpenUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = uri.ToString(),
                    UseShellExecute = true
                });
            }
            catch
            {

            }
        }
        private void OpenItemEditor(ListItem? item, bool isNew)
        {
            if (item == null || currentViewModel is not ListViewModel listVM)
                return;

            if (!FlushProgress()) return;
            var editor = ListItemDetailViewModel;
            editor.CurrentListItem = null;
            editor.Labels = listVM._list.Labels;
            editor.IsNewItem = isNew;
            editor.CurrentListid = listVM._list.id;
            editor.BeginEdit(item);

            var byId = editor.Genres.ToDictionary(g => g.id);
            var noneGenre = byId.GetValueOrDefault(-1) ?? new Genre { id = -1, name = "None" };
            for (int index = 1; index <= 6; index++)
                AssignGenreProperty(index, item.genres, byId, noneGenre);

            IsListItemDetailViewOpen = true;
            Track(new(Screen.ItemEditor, listVM._list.id, isNew ? null : item.id));
        }

        private void AssignGenreProperty(int index, ObservableCollection<Genre> itemGenres, Dictionary<int, Genre> byId, Genre noneGenre)
        {
            var genre = itemGenres.Count > index - 1 && byId.TryGetValue(itemGenres[index - 1].id, out var g) 
                ? g 
                : noneGenre;

            switch (index)
            {
                case 1: ListItemDetailViewModel.Genre1 = genre; break;
                case 2: ListItemDetailViewModel.Genre2 = genre; break;
                case 3: ListItemDetailViewModel.Genre3 = genre; break;
                case 4: ListItemDetailViewModel.Genre4 = genre; break;
                case 5: ListItemDetailViewModel.Genre5 = genre; break;
                case 6: ListItemDetailViewModel.Genre6 = genre; break;
            }
        }
        internal void CloseListItemDetailView(bool committed)
        {
            history.Dismiss(Screen.ItemEditor, committed);
            if (currentViewModel is ListViewModel listVM)
            {
                listVM.LoadItems(listVM._list, listVM.SelectedGenreSortOption, listVM.SelectedSortingOption, listVM.FilteringTitle, listVM.Status, listVM.ItemsPerPage, (int)listVM.CurrentPage);
            }
            IsListItemDetailViewOpen = false;
            if (currentViewModel is ListViewModel refreshed)
                history.UpdatePage(refreshed.Location);
            ListItemDetailViewModel.ResetGenres();
        }
        private void OpenEditList(Models.List currentList)
        {
            if (!FlushProgress()) return;
            CreateListViewModel.LoadLabels(currentList.Labels);
            CreateListViewModel.IsNewList = false;
            CreateListViewModel.WindowTitle = "Edit List";
            CreateListViewModel.CurrentList = currentList;
            CreateListViewModel.ListTitle = currentList.title;
            CreateListViewModel.CoverImageData = currentList.coverImage;
            CreateListViewModel.CoverPreview = currentList.coverImage;
            IsCreateListOpen = true;
            Track(new(Screen.ListEditor, currentList.id));
        }
        private async Task InitializeAsync()
        {
            // Don't trigger OAuth if user never signed in before
            if (!GoogleDriveAuth.TokenDirHasTokens())
            {
                IsLoggedIn = false;
                return;
            }

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                _drive = await GoogleDriveAuth.CreateDriveServiceAsync(cts.Token);
                SetupSyncScheduler(_drive);

                IsLoggedIn = true;
            }
            catch (OperationCanceledException)
            {
                IsLoggedIn = false;
            }
            catch (Exception)
            {
                // Tokens exist but aren't valid anymore (revoked, etc.)
                IsLoggedIn = false;
            }
            if (IsLoggedIn)
            {
                await CheckSyncConflict();
            }
        }
        private async Task SignInAsync()
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(1));

                _drive = await GoogleDriveAuth.CreateDriveServiceAsync(cts.Token);

                SetupSyncScheduler(_drive);
                await AppDialog.ShowAsync(
                    "Successfully logged in.",
                    "Successful Login", MessageBoxImage.Information);

                IsLoggedIn = true;

                if (IsLoggedIn)
                {
                    await CheckSyncConflict();
                }
            }
            catch (OperationCanceledException)
            {
                await AppDialog.ShowAsync(
                    "Login timed out or was cancelled. Close the browser window and try again.",
                    "Login cancelled", MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                await AppDialog.ShowAsync(
                    ex.Message,
                    "Failed Login", MessageBoxImage.Error);
            }
        }
        private async Task SignOutAsync()
        {
            try
            {
                GoogleDriveAuth.SignOutLocal();
                IsLoggedIn = false;

                SyncCoordinator.NotifyDbChanged = null;
                SyncCoordinator.SyncNowAsync = null;
                _syncScheduler?.Dispose();
                _syncScheduler = null;
                SyncStateManager.Current.IsAutoSyncEnabled = false;
                SyncStateManager.Save();

                await AppDialog.ShowAsync(
                    "Successfully logged out.",
                    "Successful Logout", MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                await AppDialog.ShowAsync(
                    ex.Message,
                    "Failed Logout", MessageBoxImage.Error);
            }
        }

        public void ReportSyncActivity(string? activity)
        {
            var dispatcher = Application.Current.Dispatcher;
            if (dispatcher.CheckAccess())
            {
                SyncActivityText = activity;
            }
            else
            {
                dispatcher.Invoke(() => SyncActivityText = activity);
            }
        }

        private void SetupSyncScheduler(DriveService drive)
        {
            var cloudSync = new CloudSyncService(drive);
            cloudSync.SyncActivityChanged += ReportSyncActivity;

            _syncScheduler = new SyncDebounceScheduler(
                syncActionAsync: async ct =>
                {
                    if (!await Application.Current.Dispatcher.InvokeAsync(FlushProgress))
                        throw new InvalidOperationException("Could not save progress before uploading.");
                    await cloudSync.UploadCurrentDbAsync(ct);
                },
                approveAutomatic: ct => SyncCoordinator.AutoSyncEnabled
                    ? ApproveUploadAsync(new GoogleDriveSyncProvider(drive), false, ct)
                    : Task.FromResult(false),
                debounceDelay: TimeSpan.FromSeconds(20),
                maxWait: TimeSpan.FromMinutes(2));
            _syncScheduler.UploadFinished += () => ReportSyncActivity(null);
            _syncScheduler.DebounceProgressChanged += (progress, version) =>
            {
                var dispatcher = Application.Current.Dispatcher;
                void ApplyProgress()
                {
                    if (version <= _lastSyncDebounceProgressVersion)
                    {
                        return;
                    }

                    _lastSyncDebounceProgressVersion = version;
                    SyncDebounceProgress = progress;
                }

                if (dispatcher.CheckAccess())
                {
                    ApplyProgress();
                }
                else
                {
                    dispatcher.Invoke(ApplyProgress);
                }
            };

            SyncCoordinator.NotifyDbChanged = _syncScheduler.NotifyDbChanged;
            SyncCoordinator.SyncNowAsync = _syncScheduler.SyncNowAsync;
        }
        private void OpenSyncChoice()
        {
            IsSyncChoiceViewOpen = true;
        }
        private void CloseSyncChoice()
        {
            IsSyncChoiceViewOpen = false;
        }

        public bool IsCheckingUpload { get; private set; }

        private async Task SyncNow()
        {
            if (!IsLoggedIn || _drive == null || _syncScheduler == null || SyncActivityText != null)
                return;

            var provider = new GoogleDriveSyncProvider(_drive);
            try
            {
                if (await _syncScheduler.RequestUploadAsync(() => ApproveUploadAsync(provider, true, CancellationToken.None)))
                    SetAutoSync(true);
            }
            catch (Exception ex)
            {
                // CloudSyncService already reports upload failures.
                Debug.WriteLine(ex);
            }
        }

        private async Task<bool> ApproveUploadAsync(GoogleDriveSyncProvider provider, bool manual, CancellationToken ct)
        {
            IsCheckingUpload = manual;
            var approved = false;
            ReportSyncActivity("Checking cloud backup");
            try
            {
                CloudBackup? inspected = null;
                async Task<CloudBackup?> ReadBackup()
                {
                    using var check = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    check.CancelAfter(TimeSpan.FromSeconds(20));
                    inspected = await provider.ReadBackupAsync(check.Token);
                    ct.ThrowIfCancellationRequested();
                    return inspected;
                }

                if (!await CloudBackup.CheckUploadAsync(SyncStateManager.Current, ReadBackup, manual ? ConfirmOverwriteAsync : null))
                {
                    if (!manual && inspected != null)
                        await Application.Current.Dispatcher.InvokeAsync(() => ShowConflict(inspected));
                    return false;
                }

                SyncStateManager.Save();
                approved = true;
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                SetAutoSync(false);
                var reason = ex is OperationCanceledException ? "The check timed out." : ex.Message;
                AppDialog.Show($"No data was uploaded. Automatic sync is paused until you retry.\n\n{reason}",
                    "Could not verify cloud backup", MessageBoxImage.Error);
                return false;
            }
            finally
            {
                IsCheckingUpload = false;
                // Keep the indicator busy while the scheduler flushes progress and starts uploading.
                if (!approved) ReportSyncActivity(null);
            }
        }

        private static Task<bool> ConfirmOverwriteAsync(CloudBackup backup)
        {
            // A declined overwrite must not be retried by the next timer or on exit.
            SetAutoSync(false);
            return AppDialog.ShowAsync(
                $"The cloud backup from {backup.CreatedUtc.ToLocalTime():g} contains changes that may be missing on this device.\n\nOverwrite it with your local data? Cancelling leaves automatic sync paused.",
                "Overwrite cloud backup?", MessageBoxImage.Warning, new DialogAction("Overwrite", Destructive: true));
        }

        private static void SetAutoSync(bool enabled)
        {
            SyncCoordinator.AutoSyncEnabled = enabled;
            SyncStateManager.Current.IsAutoSyncEnabled = enabled;
            SyncStateManager.Save();
        }

        internal void ShowConflict(CloudBackup backup)
        {
            SetAutoSync(false);
            SyncChoiceViewModel.ShowBackup(backup, SyncStateManager.Current.LastSyncedUtc, SyncStateManager.Current.LastLocalChangeUtc);
            OpenSyncChoice();
        }

        internal async Task RestoreCloudAsync(GoogleDriveSyncProvider provider, CloudBackup backup, bool overwriteLocal)
        {
            ReportSyncActivity("Downloading...");
            var path = AppDataConfig.IncomingSnapshotFilePath;
            var localChange = SyncStateManager.Current.LastLocalChangeUtc;
            await provider.DownloadVerifiedAsync(backup, path);
            if (!FlushProgress())
                throw new System.IO.IOException("Could not save pending progress. The backup was not restored.");
            if (overwriteLocal && localChange != SyncStateManager.Current.LastLocalChangeUtc)
                throw new System.IO.IOException("Local data changed during download. Review your changes before trying again.");
            // Local edits may have arrived during the startup download.
            if (!overwriteLocal && (SyncStateManager.Current.IsLocalDirty || IsListItemDetailViewOpen || IsCreateListOpen))
            {
                ShowConflict(backup);
                return;
            }
            await DatabaseSnapshotService.RestoreFromSnapshotAsync(path);
            var state = SyncStateManager.Current;
            state.LastSyncedSnapshotSha256 = backup.Hash;
            state.RestoredSnapshotCreatedUtc = backup.CreatedUtc;
            state.SyncedBackupCreatedUtc = backup.CreatedUtc;
            state.SyncedBackupDevice = backup.DeviceName;
            state.LastSyncedUtc = DateTime.UtcNow;
            state.DriveSnapshotFileId = backup.SnapshotId;
            state.DriveManifestFileId = backup.ManifestId;
            SetAutoSync(true);

            // Editors may reference records that no longer exist in the restored database.
            if (ListItemDetailViewModel.IsScrapingViewOpen)
                ListItemDetailViewModel.ScrapingViewModel.CloseScrapingViewCommand.Execute(null);
            IsListItemDetailViewOpen = false;
            if (IsCreateListOpen)
                CloseCreateList(false);
            LoadLists();
            if (CurrentViewModel is ListViewModel list && Lists.FirstOrDefault(l => l.id == list._list.id) is { } restored)
                OpenList(restored);
            else
                OpenHome();
            history.Reset(CurrentViewModel is ListViewModel page ? page.Location : new(Screen.Home));
            if (IsSettingsViewOpen) Track(new(Screen.Settings));
        }

        private async Task CheckSyncConflict()
        {
            try
            {
                var provider = new GoogleDriveSyncProvider(_drive);
                ReportSyncActivity("Checking for cloud updates");
                var backup = await provider.ReadBackupAsync(CancellationToken.None);
                if (backup == null) return;

                var state = SyncStateManager.Current;
                if (!backup.MatchesBaseline(state))
                {
                    if (state.IsLocalDirty || IsListItemDetailViewOpen || IsCreateListOpen)
                        ShowConflict(backup);
                    else
                        await RestoreCloudAsync(provider, backup, overwriteLocal: false);
                    return;
                }

                SetAutoSync(true);
                if (state.IsLocalDirty && SyncCoordinator.SyncNowAsync is { } sync)
                    await sync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            finally
            {
                ReportSyncActivity(null);
            }
        }

        private void UpdateSyncIndicator()
        {
            var state = SyncStateManager.Current;

            OnPropertyChanged(nameof(LastSyncText));
            OnPropertyChanged(nameof(SyncedBackupText));
            OnPropertyChanged(nameof(LocalChangeText));
            OnPropertyChanged(nameof(LocalStateText));
            OnPropertyChanged(nameof(AutomaticSyncText));
            SyncIndicator = !state.IsAutoSyncEnabled ? SyncIndicatorState.Paused
                : state.IsLocalDirty ? SyncIndicatorState.PendingUpload
                : SyncIndicatorState.UpToDate;
        }

        public bool NeedsExitSync()
        {
            var state = SyncStateManager.Current;
            return (IsLoggedIn && state.IsAutoSyncEnabled && state.IsLocalDirty)
                || _syncScheduler?.IsSyncInProgress == true;
        }
    }
}
