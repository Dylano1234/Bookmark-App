using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Bookmark_App.DataAccess;
using Bookmark_App.Scraping;
using Microsoft.Win32;

namespace Bookmark_App.ViewModels
{
    public partial class ScrapingViewModel : ObservableObject
    {
        private string _scrapingUrl = string.Empty;
        public string ScrapingUrl
        {
            get => _scrapingUrl;
            set => SetProperty(ref _scrapingUrl, value);
        }

        private string _configFileName = string.Empty;
        public string ConfigFileName
        {
            get => _configFileName;
            set => SetProperty(ref _configFileName, value);
        }

        private string? _selectedConfigFilePath;
        public string? SelectedConfigFilePath
        {
            get => _selectedConfigFilePath;
            private set => SetProperty(ref _selectedConfigFilePath, value);
        }

        public ListItemDetailViewModel ListItemDetailViewModel;

        public ICommand CloseScrapingViewCommand { get; }
        public ICommand SelectConfigCommand { get; }
        public IAsyncRelayCommand StartScrapingCommand { get; }
        public ScrapingViewModel(ListItemDetailViewModel listItemDetailViewModel)
        {
            CloseScrapingViewCommand = new RelayCommand(CloseScrapingView);
            SelectConfigCommand = new RelayCommand(SelectConfig);
            StartScrapingCommand = new AsyncRelayCommand(StartScraping);

            ListItemDetailViewModel = listItemDetailViewModel;
        }

        private void SelectConfig()
        {
            var dialog = new OpenFileDialog
            {
                InitialDirectory = AppDataConfig.ScrapingConfigDirectory,
                Filter = "JSON files (*.json)|*.json",
                DefaultExt = ".json",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                var scrapingConfig = ScrapingConfig.Load(dialog.FileName);
                SelectedConfigFilePath = dialog.FileName;
                ConfigFileName = scrapingConfig.Name;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(
                    $"Could not load scraping config: {ex.Message}",
                    "Invalid scraping config",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void CloseScrapingView()
        {
            ListItemDetailViewModel.IsScrapingViewOpen = false;
            ScrapingUrl = string.Empty;
            SelectedConfigFilePath = null;
            ConfigFileName = string.Empty;
        }
        private async Task StartScraping()
        {
            string html;
            var imageInaccessible = false;
            var chapterNumberUnparsed = false;
            try
            {
                var scrapingConfig = ScrapingConfig.Load(SelectedConfigFilePath);
                await using var browserService = new BrowserService();
                await browserService.InitializeAsync();
                html = await browserService.GetPageContentAsync(ScrapingUrl, scrapingConfig);

                if (html.Contains("challenge-error-text", StringComparison.OrdinalIgnoreCase) ||
                    html.Contains("cf-challenge", StringComparison.OrdinalIgnoreCase))
                {
                    throw new CloudflareChallengeException();
                }

                var htmlParser = new HtmlParser();
                var existingGenres = ListItemDetailViewModel.Genres
                    .Where(genre => genre.id != -1)
                    .ToList();
                var pageUri = Uri.TryCreate(browserService.FinalUrl, UriKind.Absolute, out var finalUri)
                    ? finalUri
                    : new Uri(ScrapingUrl);
                var scrapeResult = await htmlParser.ParseAsync(
                    html,
                    existingGenres,
                    pageUri,
                    browserService,
                    scrapingConfig);
                var listItem = scrapeResult.Item;
                imageInaccessible = scrapeResult.ImageInaccessible;
                chapterNumberUnparsed = scrapeResult.ChapterNumberUnparsed;

                if (ListItemDetailViewModel.CurrentListItem == null)
                {
                    throw new InvalidOperationException("No item is selected to receive scraped data.");
                }

                if (!string.IsNullOrWhiteSpace(listItem.title))
                {
                    ListItemDetailViewModel.CurrentListItem.title = listItem.title;
                }

                if (scrapeResult.ProgressMax.HasValue)
                {
                    ListItemDetailViewModel.CurrentListItem.progressMax = scrapeResult.ProgressMax.Value;
                }

                ListItemDetailViewModel.CurrentListItem.url = ScrapingUrl;
                if (listItem.coverImage is { Length: > 0 })
                {
                    ListItemDetailViewModel.CurrentListItem.coverImage = listItem.coverImage;
                }

                if (listItem.genres.Count > 0)
                {
                    ListItemDetailViewModel.CurrentListItem.genres.Clear();
                    foreach (var genre in listItem.genres)
                    {
                        ListItemDetailViewModel.CurrentListItem.genres.Add(genre);
                    }

                    ListItemDetailViewModel.Genre1 = listItem.genres[0];
                    ListItemDetailViewModel.Genre2 = listItem.genres.Count > 1 ? listItem.genres[1] : null;
                    ListItemDetailViewModel.Genre3 = listItem.genres.Count > 2 ? listItem.genres[2] : null;
                    ListItemDetailViewModel.Genre4 = listItem.genres.Count > 3 ? listItem.genres[3] : null;
                    ListItemDetailViewModel.Genre5 = listItem.genres.Count > 4 ? listItem.genres[4] : null;
                    ListItemDetailViewModel.Genre6 = listItem.genres.Count > 5 ? listItem.genres[5] : null;
                }
                CloseScrapingView();

            }
            catch (CloudflareChallengeException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Scraping failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            catch (TimeoutException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Scraping fields not found",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Scraping failed: {ex.Message}",
                    "Scraping failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            var warnings = new List<string>();
            if (imageInaccessible)
            {
                warnings.Add("The cover image could not be accessed. The item was scraped without a cover image.");
            }

            if (chapterNumberUnparsed)
            {
                warnings.Add("The latest chapter number could not be parsed. The existing chapter progress was left unchanged.");
            }

            if (warnings.Count > 0)
            {
                MessageBox.Show(
                    $"Scraping completed with the following issues:{Environment.NewLine}{Environment.NewLine}{string.Join(Environment.NewLine, warnings)}",
                    "Scraping completed with warnings",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
    }
}
