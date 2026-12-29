using Bookmark_App.Models;
using Bookmark_App.Scraping;
using Bookmark_App.ViewModels;
using System.Globalization;

namespace Bookmark_App.Tests;

public class ScrapingConfigTests
{
    [Theory]
    [InlineData(" ", null, "- URL is required.\n- Website config is required.\n")]
    [InlineData("invalid address", "config.json", "- URL must be a valid address.\n")]
    [InlineData("https://example.com", "config.json", "")]
    public void ScrapingReportsAllInputErrors(string url, string? config, string expected)
    {
        Assert.Equal(expected, ScrapingViewModel.ValidateInputs(url, config));
    }

    [Fact]
    public async Task Load_RejectsEmptyConfigBeforeJsonParsing()
    {
        var configPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(configPath, string.Empty);

            var exception = Assert.Throws<InvalidDataException>(() => ScrapingConfig.Load(configPath));

            Assert.Equal("The scraping config file is empty or invalid.", exception.Message);
        }
        finally
        {
            File.Delete(configPath);
        }
    }

    [Fact]
    public async Task Load_RejectsConfigWithoutTemplateFields()
    {
        var configPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(configPath, """
                {
                  "name": "Test",
                  "fields": {
                    "status": { "selector": ".status", "attribute": null }
                  }
                }
                """);

            var exception = Assert.Throws<InvalidDataException>(() => ScrapingConfig.Load(configPath));

            Assert.Contains("at least one field from the template", exception.Message);
        }
        finally
        {
            File.Delete(configPath);
        }
    }

    [Fact]
    public async Task LoadAndParseAsync_UsesConfiguredSelectors()
    {
        var configPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(configPath, """
                {
                  "name": "Test",
                  "fields": {
                    "title": { "selector": ".configured-title", "attribute": null },
                    "image": { "selector": "", "attribute": "src" },
                    "status": { "selector": ".configured-status", "attribute": null },
                    "latestChapter": { "selector": ".configured-chapter", "attribute": null },
                    "genres": {
                      "mode": "multiple",
                      "selector": ".configured-genre",
                      "selectors": []
                    }
                  }
                }
                """);

            var config = ScrapingConfig.Load(configPath);
            var html = """
                <h2 class="configured-title">If You So Desire<br>   My Despair</h2>
                <span class="configured-status">Completed</span>
                <span class="configured-chapter">102 Episodes</span>
                <span class="configured-genre">Action</span>
                <span class="configured-genre">Comedy</span>
                """;
            var existingGenres = new[]
            {
                new Genre(1, "Action"),
                new Genre(2, "Comedy"),
                new Genre(3, "Drama")
            };
            await using var browserService = new BrowserService();
            var htmlParser = new HtmlParser();

            var scrapeResult = await htmlParser.ParseAsync(
                html,
                existingGenres,
                new Uri("https://example.com"),
                browserService,
                config);
            var item = scrapeResult.Item;

            Assert.Equal("If You So Desire My Despair", item.title);
            Assert.Equal(102, item.progressMax);
            Assert.Equal(new[] { "Action", "Comedy" }, item.genres.Select(genre => genre.name));
        }
        finally
        {
            File.Delete(configPath);
        }
    }

    [Fact]
    public async Task ParseAsync_IndividualGenreModeUsesEachConfiguredSelector()
    {
        var configPath = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(configPath, """
                {
                  "name": "Test",
                  "fields": {
                    "genres": {
                      "mode": "individual",
                      "selector": ".shared-genre",
                      "selectors": ["#first-genre", "#second-genre"]
                    }
                  }
                }
                """);

            var config = ScrapingConfig.Load(configPath);
            var html = """
                <span id="first-genre">Action</span>
                <span id="second-genre">Comedy</span>
                <span class="shared-genre">Must not be used</span>
                """;
            var existingGenres = new[]
            {
                new Genre(1, "Action"),
                new Genre(2, "Comedy"),
                new Genre(3, "Must not be used")
            };
            await using var browserService = new BrowserService();
            var htmlParser = new HtmlParser();

            var scrapeResult = await htmlParser.ParseAsync(
                html,
                existingGenres,
                new Uri("https://example.com"),
                browserService,
                config);
            var item = scrapeResult.Item;

            Assert.Equal(new[] { "Action", "Comedy" }, item.genres.Select(genre => genre.name));
        }
        finally
        {
            File.Delete(configPath);
        }
    }

    [Theory]
    [InlineData("Season 2 Chapter 104", "104", false)]
    [InlineData("Vol. 12 Episode 23", "23", false)]
    [InlineData("Chapter 12,5", "12.5", false)]
    [InlineData("Chapter 1,234", "1234", false)]
    [InlineData("Chapter 1.234.567", "1234567", false)]
    [InlineData("Chapter 999999999999999999999999999999999", null, true)]
    [InlineData("No chapter listed", null, true)]
    public async Task ParseAsync_HandlesChapterNumberFormatsSafely(
        string chapterText,
        string? expectedProgressMax,
        bool expectedChapterNumberUnparsed)
    {
        var config = new ScrapingConfig
        {
            Fields = new ScrapingConfigFields
            {
                LatestChapter = new ScrapingFieldConfig { Selector = ".chapter" }
            }
        };
        var html = $"<span class=\"chapter\">{chapterText}</span>";
        var parser = new HtmlParser();
        await using var browserService = new BrowserService();

        var result = await parser.ParseAsync(
            html,
            Array.Empty<Genre>(),
            new Uri("https://example.com"),
            browserService,
            config);

        Assert.Equal(
            expectedProgressMax is null ? null : decimal.Parse(expectedProgressMax, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            result.ProgressMax?.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(expectedChapterNumberUnparsed, result.ChapterNumberUnparsed);
    }

    [Fact]
    public async Task ParseAsync_WhenCoverUrlIsMalformed_ReportsImageInaccessible()
    {
        var config = new ScrapingConfig
        {
            Fields = new ScrapingConfigFields
            {
                Image = new ScrapingFieldConfig { Selector = ".cover", Attribute = "src" }
            }
        };
        var html = "<img class=\"cover\" src=\"http://[invalid\" />";
        var parser = new HtmlParser();
        await using var browserService = new BrowserService();

        var result = await parser.ParseAsync(
            html,
            Array.Empty<Genre>(),
            new Uri("https://example.com/page"),
            browserService,
            config);

        Assert.True(result.ImageInaccessible);
        Assert.Null(result.Item.coverImage);
    }
}
