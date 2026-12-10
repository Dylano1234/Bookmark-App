using Microsoft.Playwright;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using Bookmark_App.DataAccess;

namespace Bookmark_App.Scraping
{
    public class BrowserService : IAsyncDisposable
    {
        private IPlaywright? _playwright;
        private IBrowserContext? _browser;

        public BrowserService()
        {
        }

        internal BrowserService(IBrowserContext browser)
        {
            _browser = browser ?? throw new ArgumentNullException(nameof(browser));
        }

        public async Task InitializeAsync()
        {
            if (_browser is not null)
                return;

            _playwright = await Playwright.CreateAsync();
            var userDataDirectory = Path.Combine(DbConfig.AppDataRoot, "browser-user-data");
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
                MessageBox.Show(
                    "Google Chrome is not installed or could not be found. Install Chrome, then try scraping again.",
                    "Chrome required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            
        }

        public async Task<string> GetPageContentAsync(string url)
        {
            if (_browser is null)
                throw new InvalidOperationException(
                    "BrowserService has not been initialized.");


            var page = await _browser.NewPageAsync();

            await page.GotoAsync(url, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 30_000
            });

            await page.WaitForTimeoutAsync(3000);

            return await page.ContentAsync();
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
            if (_browser is not null)
            {
                await _browser.CloseAsync();
                _browser = null;
            }

            _playwright?.Dispose();
            _playwright = null;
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
}
