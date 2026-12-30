using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Bookmark_App.DataAccess;
using Bookmark_App.Scraping;
using Bookmark_App.Services;
using Microsoft.Win32;

namespace Bookmark_App.ViewModels
{
    public partial class ScrapingViewModel : ObservableObject
    {
        public static string GuideUrl => $"{ReleaseCheck.Repository}/blob/07d3a239c42472a954451fb50f077cd44543733e/GUIDE.md#website-scraping";

        [ObservableProperty]
        private string? activity;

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
            StartScrapingCommand = new AsyncRelayCommand(StartScraping);
            CloseScrapingViewCommand = new RelayCommand(() =>
            {
                StartScrapingCommand.Cancel();
                CloseScrapingView();
            });
            SelectConfigCommand = new RelayCommand(SelectConfig);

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

            var config = LoadConfig(dialog.FileName);
            if (config == null) return;
            SelectedConfigFilePath = dialog.FileName;
            ConfigFileName = config.Name;
        }

        private static ScrapingConfig? LoadConfig(string path)
        {
            try
            {
                return ScrapingConfig.Load(path);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
            {
                AppDialog.ShowValidationErrors($"- Website config could not be loaded. {ex.Message}");
                return null;
            }
        }

        private void CloseScrapingView()
        {
            ListItemDetailViewModel.IsScrapingViewOpen = false;
            ScrapingUrl = string.Empty;
            SelectedConfigFilePath = null;
            ConfigFileName = string.Empty;
        }
        internal static string ValidateInputs(string? url, string? configPath)
        {
            var errors = string.Empty;
            if (string.IsNullOrWhiteSpace(url))
                errors += ValidationResult.Required("URL");
            else if (!Uri.TryCreate(url, UriKind.Absolute, out _))
                errors += "- URL must be a valid address.\n";

            if (string.IsNullOrWhiteSpace(configPath))
                errors += ValidationResult.Required("Website config");
            return errors;
        }

        private async Task<(Models.ListItem Item, bool ImageInaccessible, decimal? ProgressMax, bool ChapterNumberUnparsed)>
            ExtractAsync(string url, ScrapingConfig config, CancellationToken ct)
        {
            Activity = "Starting browser…";
            await using var browser = new BrowserService();
            await browser.InitializeAsync(ct);
            ct.ThrowIfCancellationRequested();

            // Playwright navigation has no token overload. Leaving this scope closes the
            // browser context and aborts pending requests before results can be applied.
            Activity = "Loading website…";
            var html = await browser.GetPageContentAsync(url, config).WaitAsync(ct);
            if (html.Contains("challenge-error-text", StringComparison.OrdinalIgnoreCase) ||
                html.Contains("cf-challenge", StringComparison.OrdinalIgnoreCase))
                throw new CloudflareChallengeException();

            Activity = "Extracting information…";
            var genres = ListItemDetailViewModel.Genres.Where(g => g.id != -1).ToList();
            var pageUri = Uri.TryCreate(browser.FinalUrl, UriKind.Absolute, out var finalUri) ? finalUri : new Uri(url);
            return await new HtmlParser().ParseAsync(html, genres, pageUri, browser, config).WaitAsync(ct);
        }

        private async Task StartScraping(CancellationToken ct)
        {
            var errors = ValidateInputs(ScrapingUrl, SelectedConfigFilePath);
            if (errors.Length != 0)
            {
                AppDialog.ShowValidationErrors(errors);
                return;
            }

            var scrapingConfig = LoadConfig(SelectedConfigFilePath!);
            if (scrapingConfig == null) return;

            var target = ListItemDetailViewModel.CurrentListItem;
            if (target == null) return;
            if (!ListItemDetailViewModel.IsNewItem && !await AppDialog.ShowAsync(
                "Scraping will replace the URL and overwrite existing fields when it finds a title, cover, genres or maximum progress. " +
                "You can review the changes before saving.",
                "Overwrite item fields?", MessageBoxImage.Warning, new DialogAction("Scrape", Destructive: true)))
                return;

            var url = ScrapingUrl;
            var imageInaccessible = false;
            var chapterNumberUnparsed = false;
            try
            {
                var scrapeResult = await ExtractAsync(url, scrapingConfig, ct);
                if (ct.IsCancellationRequested || !ListItemDetailViewModel.IsScrapingViewOpen ||
                    !ReferenceEquals(target, ListItemDetailViewModel.CurrentListItem))
                    return;

                var listItem = scrapeResult.Item;
                imageInaccessible = scrapeResult.ImageInaccessible;
                chapterNumberUnparsed = scrapeResult.ChapterNumberUnparsed;
                if (!string.IsNullOrWhiteSpace(listItem.title))
                {
                    target.title = listItem.title;
                }

                if (scrapeResult.ProgressMax.HasValue && ListItemDetailViewModel.Numbers is { } numbers)
                {
                    numbers.Maximum = ItemNumberInputs.Format(scrapeResult.ProgressMax.Value);
                }

                target.url = url;
                if (listItem.coverImage is { Length: > 0 })
                {
                    target.coverImage = listItem.coverImage;
                }

                if (listItem.genres.Count > 0)
                {
                    target.genres.Clear();
                    foreach (var genre in listItem.genres)
                    {
                        target.genres.Add(genre);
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
            catch (Exception) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (CloudflareChallengeException ex)
            {
                AppDialog.Show(
                    ex.Message,
                    "Scraping failed", MessageBoxImage.Warning);
                return;
            }
            catch (TimeoutException ex)
            {
                AppDialog.Show(
                    ex.Message,
                    "Scraping fields not found", MessageBoxImage.Warning);
                return;
            }
            catch (Exception ex)
            {
                AppDialog.Show(
                    $"Scraping failed: {ex.Message}",
                    "Scraping failed", MessageBoxImage.Error);
                return;
            }

            finally
            {
                Activity = null;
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
                AppDialog.Show(
                    $"Scraping completed with the following issues:{Environment.NewLine}{Environment.NewLine}{string.Join(Environment.NewLine, warnings)}",
                    "Scraping completed with warnings", MessageBoxImage.Information);
            }
        }
    }
}
