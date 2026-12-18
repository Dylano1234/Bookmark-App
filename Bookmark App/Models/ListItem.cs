using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Bookmark_App.Models
{
    public class ListItem : INotifyPropertyChanged
    {
        private int _id;
        public int id
        {
            get => _id;
            set
            {
                if (_id == value) return;
                _id = value;
                OnPropertyChanged(nameof(id));
            }
        }

        private string? _title;
        public string? title
        {
            get => _title;
            set
            {
                if (_title == value) return;
                _title = value;
                OnPropertyChanged(nameof(title));
            }
        }

        private string? _url;
        public string? url
        {
            get => _url;
            set
            {
                if (_url == value) return;
                _url = value;
                OnPropertyChanged(nameof(url));
            }
        }

        private byte[]? _coverImage;
        public byte[]? coverImage 
        {   
            get => _coverImage;
            set 
            {
                if (_coverImage == value) return;
                _coverImage = value;
                OnPropertyChanged(nameof(coverImage));
            }
        }

        private ItemStatus _status;
        public ItemStatus status
        {
            get => _status;
            set
            {
                if (_status == value) return;
                _status = value;
                OnPropertyChanged(nameof(status));
            }
        }

        // use backing fields so we can react to changes
        private decimal _progressCurrent;
        public decimal progressCurrent
        {
            get => _progressCurrent;
            set
            {
                if (_progressCurrent == value) return;
                _progressCurrent = value;
                RecomputeProgressText();
                OnPropertyChanged(nameof(progressCurrent));
            }
        }

        private decimal _progressMax;
        public decimal progressMax
        {
            get => _progressMax;
            set
            {
                if (_progressMax == value) return;
                _progressMax = value;
                RecomputeProgressText();
                OnPropertyChanged(nameof(progressMax));
            }
        }

        private decimal? _rating;
        public decimal? rating
        {
            get => _rating;
            set
            {
                if (_rating == value) return;
                _rating = value;
                OnPropertyChanged(nameof(rating));
            }
        }

        // ObservableCollection so changes after construction are observed
        private ObservableCollection<Genre> _genres = new ObservableCollection<Genre>();
        public ObservableCollection<Genre> genres
        {
            get => _genres;
            set
            {
                if (_genres == value) return;
                if (_genres != null)
                    _genres.CollectionChanged -= Genres_CollectionChanged;
                _genres = value ?? new ObservableCollection<Genre>();
                _genres.CollectionChanged += Genres_CollectionChanged;
                RecomputeGenresText();
                OnPropertyChanged(nameof(genres));
            }
        }

        private string? _genresText;
        public string? GenresText
        {
            get => _genresText;
            private set
            {
                if (_genresText == value) return;
                _genresText = value;
                OnPropertyChanged(nameof(GenresText));
            }
        }

        private string? _progressText;
        public string? ProgressText
        {
            get => _progressText;
            private set
            {
                if (_progressText == value) return;
                _progressText = value;
                OnPropertyChanged(nameof(ProgressText));
            }
        }

        private string? _releaseSchedule;
        public string? ReleaseSchedule
        {
            get => _releaseSchedule;
            set
            {
                if (_releaseSchedule == value) return;
                _releaseSchedule = value;
                OnPropertyChanged(nameof(ReleaseSchedule));
            }
        }

        private decimal? _incrementLimit = 0.0m;
        public decimal? IncrementLimit
        {
            get => _incrementLimit;
            set
            {
                if (_incrementLimit == value) return;
                _incrementLimit = value;
                OnPropertyChanged(nameof(IncrementLimit));
            }
        }

        private decimal? _incrementAmount = 1.0m;
        public decimal? IncrementAmount
        {
            get => _incrementAmount;
            set
            {
                if (_incrementAmount == value) return;
                _incrementAmount = value;
                OnPropertyChanged(nameof(IncrementAmount));
            }
        }

        public ListItem(int id, string title, string url, byte[] coverImage, ItemStatus status, decimal progressCurrent, decimal progressMax, decimal rating, List<Genre> genres)
        {
            this.id = id;
            this.title = title;
            this.url = url;
            this.coverImage = coverImage;
            this.status = status;
            this.progressCurrent = progressCurrent;
            this.progressMax = progressMax;
            this.rating = rating;

            // initialize observable collection from provided list and subscribe
            this._genres = new ObservableCollection<Genre>(genres ?? Enumerable.Empty<Genre>());
            this._genres.CollectionChanged += Genres_CollectionChanged;

            RecomputeGenresText();
            RecomputeProgressText();
        }

        public ListItem()
        {
            _genres = new ObservableCollection<Genre>();
            _genres.CollectionChanged += Genres_CollectionChanged;
            RecomputeGenresText();
            RecomputeProgressText();
        }

        private void Genres_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            RecomputeGenresText();
        }

        private void RecomputeGenresText()
        {
            if (genres == null || genres.Count == 0)
            {
                GenresText = "No Genres";
                return;
            }

            GenresText = string.Join(", ", genres.Select(g => g?.name ?? string.Empty).Where(s => !string.IsNullOrEmpty(s)));
        }

        private void RecomputeProgressText()
        {
            const string progressFormat = "0.############################";
            ProgressText = FormattableString.Invariant($"{progressCurrent.ToString(progressFormat, System.Globalization.CultureInfo.InvariantCulture)} / {progressMax.ToString(progressFormat, System.Globalization.CultureInfo.InvariantCulture)}");
        }

        // INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        public Genre Genre
        {
            get => default;
            set
            {
            }
        }

        public ItemStatus ItemStatus
        {
            get => default;
            set
            {
            }
        }
    }
}
