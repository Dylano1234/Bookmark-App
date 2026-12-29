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
        private readonly Dictionary<Models.ListItem, DispatcherTimer> _progressDebounceTimers = new();

        public ICommand SetStatusCommand { get; }
        public ICommand SetSelectedGenreSortOptionCommand { get; }
        public ICommand SetSelectedSortingOptionCommand { get; }
        public ICommand OpenCreateListItemCommand { get; }
        public ICommand FirstPageCommand { get; }
        public ICommand PreviousPageCommand { get; }
        public ICommand NextPageCommand { get; }
        public ICommand LastPageCommand { get; }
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

        public ListViewModel(Models.List list, ItemService itemService, GenreService genreService)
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
            FirstPageCommand = new RelayCommand(FirstPage);
            PreviousPageCommand = new RelayCommand(PreviousPage);
            NextPageCommand = new RelayCommand(NextPage);
            LastPageCommand = new RelayCommand(LastPage);
            IncrementProgressCommand = new RelayCommand<Models.ListItem>(IncrementProgress);

            StatusNames = Enum.GetValues<ItemStatus>().ToDictionary(status => status.ToString(), Labels.Status);
            string[] keys = ["Title Ascending", "Title Descending", "Status", "Rating Ascending",
                "Rating Descending", "Progress Ascending", "Progress Descending"];
            SortingOptions = keys.ToDictionary(key => key, Labels.SortLabel);
            SelectedSortingOption = "Status";

            Status = ItemStatus.All;


            LoadGenres();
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
            if (status == ItemStatus.All)
            {
                if(SelectedSortingOption == "Title Ascending")
                {
                    SelectedSortingOption = "Status";
                }
            }
            else
            {
                if (SelectedSortingOption == "Status")
                {
                    SelectedSortingOption = "Title Ascending";
                }
            }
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
            Items.Clear();
            LoadPageNumbers();
            if (currentPage > TotalPages)
                CurrentPage = currentPage = TotalPages.Value;
            foreach (var l in _itemService.GetAllItemsByList(list, genreFilter, sort, titleSearch, status, itemsPerPage, currentPage))
                Items.Add(l);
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
                SelectedGenreSortOption = Genres[0]; // Select "All Genres" by default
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

        private void FirstPage()
        {
            CurrentPage = 1;
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }
        private void PreviousPage()
        {
            if (CurrentPage == 1)
            {
                return;
            }
            CurrentPage--;
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }
        private void NextPage()
        {
            if (CurrentPage >= TotalPages)
            {
                return;
            }
            CurrentPage++;
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }
        private void LastPage()
        {
            CurrentPage = TotalPages;
            LoadItems(_list, SelectedGenreSortOption, SelectedSortingOption, FilteringTitle, Status, ItemsPerPage, (int)CurrentPage);
            RequestScrollToTop();
        }
        private void LoadPageNumbers()
        {
            var count = _itemService.GetItemCount(_list, SelectedGenreSortOption, FilteringTitle, Status);
            TotalPages = Math.Max(1, (count + ItemsPerPage - 1) / ItemsPerPage);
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

            // If we're already caught up, also advance the maximum progress.
            if (next >= item.progressMax)
            {
                item.progressMax = next;
            }

            item.progressCurrent = next;

            if (!_progressDebounceTimers.TryGetValue(item, out var timer))
            {
                timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(1000)
                };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    _progressDebounceTimers.Remove(item);
                    _itemService.UpdateItem(item);

                    if (_progressDebounceTimers.Count == 0)
                    {
                        LoadItems(
                            _list,
                            SelectedGenreSortOption,
                            SelectedSortingOption,
                            FilteringTitle,
                            Status,
                            ItemsPerPage,
                            (int)CurrentPage);
                    }
                };
                _progressDebounceTimers.Add(item, timer);
            }

            timer.Stop();
            timer.Start();
        }
    }
}
