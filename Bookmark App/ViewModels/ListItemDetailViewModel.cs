using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Bookmark_App.ViewModels
{
    public partial class ListItemDetailViewModel : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HeaderTitle))]
        private bool _isNewItem;

        public string HeaderTitle => IsNewItem ? "Create New Item" : "Edit Item";

        [ObservableProperty]
        private ItemNumberInputs? numbers;

        private ListItem? original;
        private string? OriginalTitle => original?.title;

        internal void BeginEdit(ListItem item)
        {
            original = item;
            CurrentListItem = new ListItem
            {
                id = item.id, title = item.title, url = item.url, status = item.status,
                progressCurrent = item.progressCurrent, progressMax = item.progressMax,
                rating = item.rating, IncrementAmount = item.IncrementAmount, IncrementLimit = item.IncrementLimit,
                ReleaseSchedule = item.ReleaseSchedule, coverImage = item.coverImage, genres = new(item.genres)
            };
        }

        internal bool HasUnsavedChanges
        {
            get
            {
                if (original == null || CurrentListItem is not { } draft || Numbers == null) return false;
                Genre?[] genres = [Genre1, Genre2, Genre3, Genre4, Genre5, Genre6];
                return (draft.title ?? "") != (original.title ?? "") || (draft.url ?? "") != (original.url ?? "") ||
                    (draft.ReleaseSchedule ?? "") != (original.ReleaseSchedule ?? "") || draft.status != original.status ||
                    !draft.coverImage.AsSpan().SequenceEqual(original.coverImage) || !Numbers.Matches(original) ||
                    !genres.Where(g => g != null && g.id != -1).Select(g => g!.id)
                        .SequenceEqual(original.genres.Select(g => g.id));
            }
        }

        private ListItem? _currentListItem;
        public ListItem? CurrentListItem
        {
            get => _currentListItem;
            set
            {
                if (SetProperty(ref _currentListItem, value))
                    Numbers = value == null ? null : new ItemNumberInputs(value);
            }
        }
        private int? _currentListid;
        public int? CurrentListid
        {
            get => _currentListid;
            set => SetProperty(ref _currentListid, value);
        }
        public byte[]? CoverImageData { get; private set; }
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Statuses))]
        private ListLabels labels = new();

        public IReadOnlyDictionary<ItemStatus, string> Statuses => Enum.GetValues<ItemStatus>()
            .Where(status => status != ItemStatus.All)
            .ToDictionary(status => status, status => Labels.Override(status.ToString()) ?? status.ToString());

        private Genre? _genre1;
        public Genre? Genre1
        {
            get => _genre1;
            set => SetProperty(ref _genre1, value);
        }

        private Genre? _genre2;
        public Genre? Genre2
        {
            get => _genre2;
            set => SetProperty(ref _genre2, value);
        }

        private Genre? _genre3;
        public Genre? Genre3
        {
            get => _genre3;
            set => SetProperty(ref _genre3, value);
        }

        private Genre? _genre4;
        public Genre? Genre4
        {
            get => _genre4;
            set => SetProperty(ref _genre4, value);
        }

        private Genre? _genre5;
        public Genre? Genre5
        {
            get => _genre5;
            set => SetProperty(ref _genre5, value);
        }

        private Genre? _genre6;
        public Genre? Genre6
        {
            get => _genre6;
            set => SetProperty(ref _genre6, value);
        }

        public ObservableCollection<Genre> Genres { get; set; } = new ObservableCollection<Genre>();
        private MainViewModel MainViewModel;
        public ScrapingViewModel ScrapingViewModel { get; }
        public ICommand SaveListItemCommand { get; }
        public ICommand SelectImageCommand { get; }
        public ICommand DeleteListItemCommand { get; }
        public ICommand RemoveImageCommand { get; }
        public ICommand GetImageFromClipboardCommand { get;  }
        public ICommand OpenScrapingViewCommand { get;  }

        private readonly Services.ItemService _itemService;
        private readonly Services.GenreService _genreService;
        private bool _isScrapingViewOpen;
        public bool IsScrapingViewOpen
        {
            get => _isScrapingViewOpen;
            set
            {
                if (SetProperty(ref _isScrapingViewOpen, value))
                    MainViewModel.TrackScraping(value);
            }
        }

        public ListItemDetailViewModel(MainViewModel mainViewModel, ItemService itemService, GenreService genreService)
        {
            _itemService = itemService;
            _genreService = genreService;
            SaveListItemCommand = new RelayCommand(SaveListItem);
            SelectImageCommand = new RelayCommand(SelectImage);
            DeleteListItemCommand = new AsyncRelayCommand(DeleteListItem);
            RemoveImageCommand = new RelayCommand(RemoveImage);
            GetImageFromClipboardCommand = new RelayCommand(GetImageFromClipboard);
            OpenScrapingViewCommand = new RelayCommand(OpenScrapingView);

            MainViewModel = mainViewModel;
            ScrapingViewModel = new ScrapingViewModel(this);

            LoadGenres();
        }
        private void SaveListItem()
        {
            if (CurrentListItem == null || Numbers == null) return;
            
            CurrentListItem.genres.Clear();
            if (Genre1 != null) 
            { 
                if (Genre1.id != -1)
                {
                    CurrentListItem.genres.Add(Genre1);
                }
            }
            if (Genre2 != null)
            {
                if (Genre2.id != -1)
                {
                    CurrentListItem.genres.Add(Genre2);
                }
            }
            if (Genre3 != null)
            {
                if (Genre3.id != -1)
                {
                    CurrentListItem.genres.Add(Genre3);
                }
            }
            if (Genre4 != null)
            {
                if (Genre4.id != -1)
                {
                    CurrentListItem.genres.Add(Genre4);
                }
            }
            if (Genre5 != null)
            {
                if (Genre5.id != -1)
                {
                    CurrentListItem.genres.Add(Genre5);
                }
            }
            if (Genre6 != null)
            {
                if (Genre6.id != -1)
                {
                    CurrentListItem.genres.Add(Genre6);
                }
            }

            var errors = Numbers.ValidateAndApply(Labels);
            if (errors.Length != 0)
            {
                AppDialog.ShowValidationErrors(errors);
                return;
            }

            var result = IsNewItem
                ? _itemService.AddItem(CurrentListItem, (int)CurrentListid)
                : _itemService.UpdateItem(CurrentListItem);

            if (!result.IsSuccess)
            {
                AppDialog.ShowValidationErrors(result.ErrorMessage);
                return;
            }

            MainViewModel.CloseListItemDetailView(committed: true);
        }
        private async Task DeleteListItem()
        {
            if (!IsNewItem && CurrentListItem != null)
            {
                var result = await AppDialog.ShowAsync(
                    $"Delete “{OriginalTitle}” from this list? This cannot be undone.",
                    "Delete item?", MessageBoxImage.Warning, new DialogAction("Delete", Destructive: true));

                if (!result)
                {
                    return;
                }

                _itemService.DeleteItem(CurrentListItem);
                MainViewModel.ForgetItem(CurrentListid.Value, CurrentListItem.id);
                MainViewModel.CloseListItemDetailView(committed: true);
            }
        }
        private void SelectImage()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Choose a cover image",
                Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Multiselect = false
            };

            if (dlg.ShowDialog() == true)
            {
                var bytes = File.ReadAllBytes(dlg.FileName);
                CoverImageData = bytes;

                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(bytes))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                }

                if (CurrentListItem != null)
                    CurrentListItem.coverImage = CoverImageData;
            }
        }
        private void LoadGenres()
        {
            Genres.Clear();
            foreach (var g in _genreService.GetAllGenres())
                Genres.Add(g);

            Genres.Add(new Genre { id = -1, name = "None" }); // Add a default "None" option
        }
        public void ResetGenres()
        {
            Genre1 = null;
            Genre2 = null;
            Genre3 = null;
            Genre4 = null;
            Genre5 = null;
            Genre6 = null;
        }

        private void RemoveImage() 
        { 
            CoverImageData = null;
            if (CurrentListItem != null)
            {
                CurrentListItem.coverImage = null;
            }
        }
        private void GetImageFromClipboard()
        {
            if (Clipboard.ContainsImage())
            {
                var bitmapSource = Clipboard.GetImage();

                JpegBitmapEncoder encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = 100;
                byte[] bit = new byte[0];
                using (MemoryStream stream = new MemoryStream())
                {
                    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                    encoder.Save(stream);
                    bit = stream.ToArray();
                    stream.Close();
                }

                CoverImageData = bit;
                if (CurrentListItem != null)
                    CurrentListItem.coverImage = CoverImageData;
            }
            else
            {
                AppDialog.Show("Clipboard does not contain an image.", "No Image in Clipboard", MessageBoxImage.Warning);
            }
        }
        private void OpenScrapingView()
        {
            ScrapingViewModel.ScrapingUrl = CurrentListItem?.url ?? string.Empty;
            IsScrapingViewOpen = true;
        }
    }
}
