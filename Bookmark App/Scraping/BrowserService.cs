using Microsoft.Playwright;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using Bookmark_App.DataAccess;

namespace Bookmark_App.Scraping
{
    public class BrowserService : IAsyncDisposable
    {
        private IPlaywright? _playwright;
        private IBrowserContext? _browser;

        public string? FinalUrl { get; private set; }

        public BrowserService()
        {
        }

        internal BrowserService(IBrowserContext browser)
        {
            _browser = browser ?? throw new ArgumentNullException(nameof(browser));
        }

        public async Task InitializeAsync(CancellationToken ct = default)
        {
            if (_browser is not null)
                return;

            ct.ThrowIfCancellationRequested();
            _playwright = await Playwright.CreateAsync();
            ct.ThrowIfCancellationRequested();
            var userDataDirectory = Path.Combine(AppDataConfig.AppDataRoot, "browser-user-data");
            Directory.CreateDirectory(userDataDirectory);

            try
            {
                _browser = await _playwright.Chromium.LaunchPersistentContextAsync(userDataDir: userDataDirectory, new BrowserTypeLaunchPersistentContextOptions
                {
                    Channel = "chrome",
                    Headless = false,
                    ViewportSize = ViewportSize.NoViewport,
                });
            }
            catch (PlaywrightException ex) when (IsChromeNotInstalled(ex))
            {
                throw new InvalidOperationException(
                    "Google Chrome is not installed or could not be found. Install Chrome, then try scraping again.",
                    ex);
            }
        }

        public async Task<string> GetPageContentAsync(string url, ScrapingConfig config)
        {
            if (_browser is null)
                throw new InvalidOperationException(
                    "BrowserService has not been initialized.");
            ArgumentNullException.ThrowIfNull(config);

            var page = await _browser.NewPageAsync();

            var response = await page.GotoAsync(url, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 10_000
            });

            if (response?.Status >= 400)
            {
                throw new HttpRequestException(
                    $"Page navigation failed: HTTP {response.Status}",
                    null,
                    (HttpStatusCode)response.Status);
            }

            FinalUrl = page.Url;
            var readinessConditions = GetReadinessConditions(config);
            try
            {
                await page.WaitForFunctionAsync(
                    "selectors => { " +
                    "const stateKey = '__bookmarkAppScrapingReadiness'; " +
                    "const states = window[stateKey] || (window[stateKey] = selectors.map(() => ({ count: -1, stableSince: 0 }))); " +
                    "const now = Date.now(); " +
                    "const ready = selectors.map(([selector, attribute], index) => { " +
                    "const elements = document.querySelectorAll(selector); " +
                    "const populatedCount = Array.from(elements).filter(element => { " +
                    "const value = attribute === null ? element.textContent : element.getAttribute(attribute); " +
                    "return typeof value === 'string' && value.trim().length > 0; " +
                    "}).length; " +
                    "const state = states[index]; " +
                    "if (populatedCount === 0) { state.count = 0; state.stableSince = 0; return false; } " +
                    "if (state.count !== populatedCount || state.stableSince === 0) { state.count = populatedCount; state.stableSince = now; return false; } " +
                    "return now - state.stableSince >= 500; " +
                    "}).every(Boolean); " +
                    "if (ready) delete window[stateKey]; " +
                    "return ready; " +
                    "}",
                    readinessConditions,
                    new PageWaitForFunctionOptions { Timeout = 10_000 });
            }
            catch (Exception ex) when (
                ex is TimeoutException ||
                ex is PlaywrightException && ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
            {
                var htmlAfterTimeout = await page.ContentAsync();
                if (htmlAfterTimeout.Contains("challenge-error-text", StringComparison.OrdinalIgnoreCase) ||
                    htmlAfterTimeout.Contains("cf-challenge", StringComparison.OrdinalIgnoreCase))
                {
                    throw new CloudflareChallengeException();
                }

                throw new TimeoutException(
                    "The configured scraping fields could not be found on this page within the time limit. Check the page URL and website config selectors.",
                    ex);
            }

            return await page.ContentAsync();
        }

        private static List<object?[]> GetReadinessConditions(ScrapingConfig config)
        {
            var conditions = new List<object?[]>();
            AddReadinessCondition(conditions, config.Fields.Title.Selector, config.Fields.Title.Attribute);
            AddReadinessCondition(conditions, config.Fields.Image.Selector, config.Fields.Image.Attribute);
            AddReadinessCondition(conditions, config.Fields.LatestChapter.Selector, config.Fields.LatestChapter.Attribute);

            var genres = config.Fields.Genres;
            if (string.Equals(genres.Mode, "multiple", StringComparison.OrdinalIgnoreCase))
            {
                AddReadinessCondition(conditions, genres.Selector, null);
            }
            else if (string.Equals(genres.Mode, "individual", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var selector in genres.Selectors)
                {
                    AddReadinessCondition(conditions, selector, null);
                }
            }

            return conditions;
        }

        private static void AddReadinessCondition(
            List<object?[]> conditions,
            string? selector,
            string? attribute)
        {
            if (!string.IsNullOrWhiteSpace(selector))
            {
                conditions.Add([selector, attribute]);
            }
        }

        public async Task<byte[]> DownloadImageAsync(string imageUrl, string refererUrl)
        {
            if (_browser is null)
                throw new InvalidOperationException(
                    "BrowserService has not been initialized.");
            var page = await _browser.NewPageAsync();
            var response = await page.APIRequest.GetAsync(imageUrl, new()
            {
                Headers = new Dictionary<string, string>
                {
                    ["Referer"] = refererUrl
                }
            });

            if (!response.Ok)
            {
                throw new HttpRequestException(
                    $"Image download failed: HTTP {response.Status}",
                    null,
                    (HttpStatusCode)response.Status);
            }

            return await response.BodyAsync();
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (_browser != null) await _browser.CloseAsync();
            }
            finally
            {
                _browser = null;
                _playwright?.Dispose();
                _playwright = null;
            }
        }

        private static bool IsChromeNotInstalled(PlaywrightException exception)
        {
            var message = exception.Message;
            return message.Contains("chrome", StringComparison.OrdinalIgnoreCase) &&
                   (message.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("doesn't exist", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("not installed", StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class CloudflareChallengeException : InvalidOperationException
    {
        public CloudflareChallengeException()
            : base("Scraping failed. The website is protected by Cloudflare.")
        {
        }
    }
}
