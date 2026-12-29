using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;

namespace Bookmark_App.ViewModels
{
    public partial class ListViewModel : ObservableObject
    {
        public Models.List _list;
        public Models.List CurrentList => _list;
        public string Title => _list.title;
        public ListLabels Labels => _list.Labels;
        public IReadOnlyDictionary<string, string> StatusNames { get; }
        private ItemStatus _status;
        public ObservableCollection<Genre> Genres { get; set; } = new ObservableCollection<Genre>();

        private Genre? _selectedGenreSortOption;
        public Genre? SelectedGenreSortOption
        {
            get => _selectedGenreSortOption;
            set
            {
                if (_selectedGenreSortOption == value) return;
                _selectedGenreSortOption = value;
                OnPropertyChanged(nameof(SelectedGenreSortOption));
                // trigger the command when selection changes
                if (SetSelectedGenreSortOptionCommand?.CanExecute(value) == true)
                    SetSelectedGenreSortOptionCommand.Execute(value);
            }
        }

        public IReadOnlyDictionary<string, string> SortingOptions { get; }

        private string? _selectedSortingOption;
        public string? SelectedSortingOption
        {
            get => _selectedSortingOption;
            set
            {
                if (_selectedSortingOption == value) return;
                _selectedSortingOption = value;
                OnPropertyChanged(nameof(SelectedSortingOption));
                // trigger the command when selection changes
                if (SetSelectedSortingOptionCommand?.CanExecute(value) == true)
                    SetSelectedSortingOptionCommand.Execute(value);
            }
        }

        private string? _filteringTitle;
        public string? FilteringTitle
        {
            get => _filteringTitle;
            set
            {
                if (_filteringTitle == value) return;
                _filteringTitle = value;
                OnPropertyChanged(nameof(FilteringTitle));
                OnPropertyChanged(nameof(HasSearch));
                OnPropertyChanged(nameof(HasFilters));
                
                // Reset and start the debounce timer on each change
                _filterDebounceTimer.Stop();
                _filterDebounceTimer.Start();
            }
        }

        public ItemStatus Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged(nameof(Status));
                }
            }
        }
        private int? _currentPage;
        public int? CurrentPage
        {
            get => _currentPage;
            set
            {
                if (_currentPage != value)
                {
                    _currentPage = value;
                    OnPropertyChanged(nameof(CurrentPage));
                }
            }
        }
        private int? _totalPages;
        public int? TotalPages
        {
            get => _totalPages;
            set
            {
                if (_totalPages != value)
                {
                    _totalPages = value;
                    OnPropertyChanged(nameof(TotalPages));
                }
            }
        }
        public int ItemsPerPage { get; set; } = 20;

        // Changed to ObservableCollection so UI updates when items change
        public ObservableCollection<Models.ListItem> Items { get; } = new ObservableCollection<Models.ListItem>();

        private readonly Services.ItemService _itemService;
        private readonly Services.GenreService _genreService;

        private readonly DispatcherTimer _filterDebounceTimer;
        private readonly DispatcherTimer _progressTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly Dictionary<ListItem, (decimal Current, decimal Maximum)> _pendingProgress = new();
        public bool HasSearch => !string.IsNullOrEmpty(FilteringTitle);
        public bool HasFilters => HasSearch || SelectedGenreSortOption?.id >= 0 || Status != ItemStatus.All;
        public bool HasPages => TotalPages > 1;
        public bool IsEmptyList { get; private set; }
        public bool NoMatches => !IsEmptyList && Items.Count == 0;
        public record StatusLabel(string Name, int Count);
        public Dictionary<string, StatusLabel> StatusLabels { get; private set; } = new();
        public ICommand ClearFiltersCommand { get; }
        internal event Action? SearchRequested;
        internal void FocusSearch() => SearchRequested?.Invoke();

        public ICommand SetStatusCommand { get; }
        public ICommand SetSelectedGenreSortOptionCommand { get; }
        public ICommand SetSelectedSortingOptionCommand { get; }
        public ICommand OpenCreateListItemCommand { get; }
        public IRelayCommand FirstPageCommand { get; }
        public IRelayCommand PreviousPageCommand { get; }
        public IRelayCommand NextPageCommand { get; }
        public IRelayCommand LastPageCommand { get; }
        public ICommand IncrementProgressCommand { get; }

        /// <summary>
        /// Event raised when scroll-to-top is requested
        /// </summary>
        public event Action? ScrollToTopRequested;

        /// <summary>
        /// Calls scroll-to-top in the view
        /// </summary>
        private void RequestScrollToTop()
        {
            ScrollToTopRequested?.Invoke();
        }

        public static readonly string[] SortKeys = ["Title Ascending", "Title Descending", "Status", "Rating Ascending",
            "Rating Descending", "Progress Ascending", "Progress Descending"];

        public ListViewModel(Models.List list, ItemService itemService, GenreService genreService,
            int pageSize = 20, string defaultSort = "Status", Settings.ListFilters? filters = null)
        {
            _itemService = itemService;
            _genreService = genreService;
            CurrentPage = 1;
            _list = list;
            
            // Initialize the debounce timer for filtering
            _filterDebounceTimer = new DispatcherTimer();
            _filterDebounceTimer.Interval = TimeSpan.FromMilliseconds(500);
            _filterDebounceTimer.Tick += FilterDebounceTimer_Tick;

            SetStatusCommand = new RelayCommand<ItemStatus>(SetStatus);
            OpenCreateListItemCommand = new RelayCommand(OpenCreateListItem);
            SetSelectedGenreSortOptionCommand = new RelayCommand<Genre>(SetSelectedGenreSortOption);
            SetSelectedSortingOptionCommand = new RelayCommand<string>(SetSelectedSortingOption);
            FirstPageCommand = new RelayCommand(FirstPage, () => CurrentPage > 1);
            PreviousPageCommand = new RelayCommand(PreviousPage, () => CurrentPage > 1);
            NextPageCommand = new RelayCommand(NextPage, () => CurrentPage < TotalPages);
            LastPageCommand = new RelayCommand(LastPage, () => CurrentPage < TotalPages);
            IncrementProgressCommand = new RelayCommand<Models.ListItem>(IncrementProgress);

            StatusNames = Enum.GetValues<ItemStatus>().ToDictionary(status => status.ToString(), Labels.Status);
            SortingOptions = SortKeys.ToDictionary(key => key, Labels.SortLabel);
            ItemsPerPage = pageSize;
            _selectedSortingOption = filters?.Sort is { } sort && SortKeys.Contains(sort) ? sort :
                SortKeys.Contains(defaultSort) ? defaultSort : "Status";
            _status = filters != null && Enum.IsDefined(filters.Status) ? filters.Status : ItemStatus.All;
            _filteringTitle = filters?.Search;
            ClearFiltersCommand = new RelayCommand(ClearFilters);
            _progressTimer.Tick += (_, _) =>
            {
                FlushProgress();
                if (SelectedSortingOption?.StartsWith("Progress ", StringComparison.Ordinal) == true)
                    LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, CurrentPage.Value);
            };


            LoadGenres();
            _selectedGenreSortOption = Genres.FirstOrDefault(g => g.id == filters?.GenreId) ?? Genres[0];
            // initial load using current filter/sort values
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
        }

        internal event Action? PageChanged;

        internal Destination Location => new(Screen.List, _list.id, Page: CurrentPage ?? 1,
            Status: Status, GenreId: SelectedGenreSortOption?.id ?? -1,
            Sort: SelectedSortingOption, Search: FilteringTitle);

        // Restore before binding the view, without firing selection commands or search timers.
        internal void RestorePage(Destination page)
        {
            _filterDebounceTimer.Stop();
            _selectedGenreSortOption = Genres.FirstOrDefault(g => g.id == page.GenreId) ?? Genres[0];
            _selectedSortingOption = page.Sort;
            _filteringTitle = page.Search;
            Status = page.Status;
            CurrentPage = page.Page;
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, page.Page);
        }

        private void SetStatus(ItemStatus status)
        {
            ResetCurrentPage();
            Status = status;
            // Update the default sort without triggering a second page load.
            if (status == ItemStatus.All && SelectedSortingOption == "Title Ascending")
                _selectedSortingOption = "Status";
            else if (status != ItemStatus.All && SelectedSortingOption == "Status")
                _selectedSortingOption = "Title Ascending";
            OnPropertyChanged(nameof(SelectedSortingOption));
            // reload items with current filters
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }

        private void OpenCreateListItem()
        {
            // Implementation for opening the create list item view
        }

        public void LoadItems(List list, Genre genreFilter, string sort, string titleSearch, ItemStatus status, int itemsPerPage, int currentPage)
        {
            FlushProgress();
            Items.Clear();
            titleSearch = titleSearch?.Trim() ?? "";
            var counts = _itemService.GetStatusCounts(list, genreFilter, titleSearch) ?? new();
            StatusLabels = Enum.GetValues<ItemStatus>().ToDictionary(key => key.ToString(),
                key => new StatusLabel(StatusNames[key.ToString()], counts.GetValueOrDefault(key)));
            OnPropertyChanged(nameof(StatusLabels));
            TotalPages = Math.Max(1, (counts.GetValueOrDefault(status) + itemsPerPage - 1) / itemsPerPage);
            if (currentPage > TotalPages)
                CurrentPage = currentPage = TotalPages.Value;
            foreach (var l in _itemService.GetAllItemsByList(list, genreFilter, sort, titleSearch, status, itemsPerPage, currentPage))
                Items.Add(l);
            IsEmptyList = Items.Count == 0 && counts.GetValueOrDefault(ItemStatus.All) == 0 &&
                (!HasFilters || _itemService.GetItemCount(list, null!, "", ItemStatus.All) == 0);
            OnPropertyChanged(nameof(IsEmptyList));
            OnPropertyChanged(nameof(NoMatches));
            OnPropertyChanged(nameof(HasFilters));
            OnPropertyChanged(nameof(HasPages));
            FirstPageCommand.NotifyCanExecuteChanged();
            PreviousPageCommand.NotifyCanExecuteChanged();
            NextPageCommand.NotifyCanExecuteChanged();
            LastPageCommand.NotifyCanExecuteChanged();
            PageChanged?.Invoke();
        }

        private void LoadGenres()
        {
            Genres.Clear();
            Genres.Add(new Genre { id = -1, name = "All Genres" });
            foreach (var g in _genreService.GetAllGenres())
                Genres.Add(g);
            if (SelectedGenreSortOption == null)
            {
                _selectedGenreSortOption = Genres[0]; // Select "All Genres" by default
            }
        }

        private void SetSelectedGenreSortOption(Genre genre)
        {
            ResetCurrentPage();
            SelectedGenreSortOption = genre;
            // reload items with new genre filter
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }

        private void SetSelectedSortingOption(string sortingOption)
        {
            SelectedSortingOption = sortingOption;
            // reload items with new sorting
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }

        private void FilterDebounceTimer_Tick(object sender, EventArgs e)
        {
            _filterDebounceTimer.Stop();
            
            // Execute the actual filter logic
            ResetCurrentPage();
            var trimmedTitle = FilteringTitle?.Trim() ?? "";
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, trimmedTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }

        private void FirstPage() => GoToPage(1);
        private void PreviousPage() => GoToPage(CurrentPage.Value - 1);
        private void NextPage() => GoToPage(CurrentPage.Value + 1);
        private void LastPage() => GoToPage(TotalPages.Value);

        internal void RefreshItems() =>
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, CurrentPage.Value);

        internal string ChangeRating(ListItem item, string input)
        {
            decimal? rating = null;
            if (!string.IsNullOrWhiteSpace(input))
            {
                if (!ItemNumberInputs.TryNumber(input.Trim(), out var value))
                    return "- Rating must be a number.";
                rating = value;
            }
            var errors = ItemService.ValidateRanges(rating, null, null);
            if (errors.Length != 0 || item.rating == rating) return errors;
            _itemService.UpdateRating(item, rating);
            if (SelectedSortingOption?.StartsWith("Rating ", StringComparison.Ordinal) == true)
                RefreshItems();
            return string.Empty;
        }

        internal void ChangeStatus(ListItem item, ItemStatus status)
        {
            if (item.status == status || !FlushProgress()) return;
            _itemService.UpdateStatus(item.id, status);
            RefreshItems();
        }

        internal void GoToPage(int page)
        {
            CurrentPage = Math.Clamp(page, 1, TotalPages ?? 1);
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, CurrentPage.Value);
            RequestScrollToTop();
        }

        private void ClearFilters()
        {
            FilteringTitle = "";
            _filterDebounceTimer.Stop();
            _selectedGenreSortOption = Genres[0];
            OnPropertyChanged(nameof(SelectedGenreSortOption));
            Status = ItemStatus.All;
            FirstPage();
        }

        private void ResetCurrentPage()
        {
            CurrentPage = 1;
        }
        private void IncrementProgress(Models.ListItem item)
        {

            decimal next = (decimal)item.progressCurrent + (decimal)item.IncrementAmount;
            decimal nextFraction = next - Math.Floor(next);

            // If the next decimal would exceed the configured limit,
            // move to the next whole number and start again at the increment amount.
            if (nextFraction != 0m && nextFraction > item.IncrementLimit)
            {
                next = Math.Floor(item.progressCurrent) + 1m + (decimal)item.IncrementAmount;
            }

            _pendingProgress.TryAdd(item, (item.progressCurrent, item.progressMax));
            item.progressMax = Math.Max(next, item.progressMax);
            item.progressCurrent = next;
            _progressTimer.Stop();
            _progressTimer.Start();
        }

        internal bool FlushProgress()
        {
            _progressTimer.Stop();
            Exception? failure = null;
            foreach (var (item, original) in _pendingProgress)
            {
                try
                {
                    _itemService.UpdateProgress(item.id, item.progressCurrent, item.progressMax);
                }
                catch (Exception ex)
                {
                    item.progressCurrent = original.Current;
                    item.progressMax = original.Maximum;
                    failure ??= ex;
                }
            }
            _pendingProgress.Clear();
            if (failure != null)
                AppDialog.Show(failure.Message, "Could not save progress", System.Windows.MessageBoxImage.Error);
            return failure == null;
        }
    }
}
