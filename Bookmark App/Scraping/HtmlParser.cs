using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bookmark_App.Models;
using Microsoft.Playwright;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace Bookmark_App.Scraping;

public class HtmlParser
{
    public async Task<(ListItem Item, bool ImageInaccessible)> ParseAsync(
        string html,
        IEnumerable<Genre> existingGenres,
        Uri pageUri,
        BrowserService browserService,
        ScrapingConfig config)
    {
        ArgumentNullException.ThrowIfNull(existingGenres);
        ArgumentNullException.ThrowIfNull(config);

        var parser = new AngleSharp.Html.Parser.HtmlParser();
        var document = parser.ParseDocument(html);
        var scrapedGenres = GetGenreNames(document, config.Fields.Genres);
        var matchingGenres = existingGenres
            .Where(genre => genre.id != -1)
            .Where(genre => scrapedGenres.Contains(genre.name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var coverUrl = GetFieldValue(document, config.Fields.Image);
        byte[]? coverImage = null;
        var imageInaccessible = false;
        if (!string.IsNullOrWhiteSpace(coverUrl))
        {
            var coverUri = new Uri(pageUri, coverUrl);
            try
            {
                coverImage = await browserService.DownloadImageAsync(coverUri.ToString(), pageUri.ToString());
            }
            catch (Exception ex) when (ex is HttpRequestException or PlaywrightException)
            {
                imageInaccessible = true;
                Debug.WriteLine($"Cover image was inaccessible: {coverUri}. {ex.Message}");
            }
        }

        var item = new ListItem
        {
            title = NormalizeWhitespace(GetFieldValue(document, config.Fields.Title)),
            genres = new ObservableCollection<Genre>(matchingGenres),
            coverImage = coverImage
        };

        var latestChapter = GetFieldValue(document, config.Fields.LatestChapter);
        if (!string.IsNullOrWhiteSpace(latestChapter))
        {
            var numberMatch = Regex.Match(latestChapter, @"\d+(?:[.,]\d+)?");
            if (numberMatch.Success)
            {
                var numberText = numberMatch.Value.Replace(',', '.');
                item.progressMax = decimal.Parse(numberText, CultureInfo.InvariantCulture);
            }
        }

        return (item, imageInaccessible);
    }

    private static string? NormalizeWhitespace(string? value)
    {
        return value == null ? null : Regex.Replace(value, @"\s+", " ").Trim();
    }

    private static string? GetFieldValue(IDocument document, ScrapingFieldConfig field)
    {
        if (string.IsNullOrWhiteSpace(field.Selector))
        {
            return null;
        }

        var element = document.QuerySelector(field.Selector);
        if (element == null)
        {
            return null;
        }

        return field.Attribute == null
            ? NormalizeWhitespace(GetTextContentWithBreaks(element))
            : element.GetAttribute(field.Attribute)?.Trim();
    }

    private static string GetTextContentWithBreaks(INode node)
    {
        var text = new StringBuilder();
        AppendTextWithBreaks(node, text);
        return text.ToString();
    }

    private static void AppendTextWithBreaks(INode node, StringBuilder text)
    {
        if (node is IElement element && string.Equals(element.LocalName, "br", StringComparison.OrdinalIgnoreCase))
        {
            text.Append(' ');
            return;
        }

        if (string.Equals(node.NodeName, "#text", StringComparison.Ordinal))
        {
            text.Append(node.TextContent);
            return;
        }

        foreach (var child in node.ChildNodes)
        {
            AppendTextWithBreaks(child, text);
        }
    }

    private static List<string> GetGenreNames(IDocument document, ScrapingGenresConfig config)
    {
        var names = new List<string>();

        if (string.Equals(config.Mode, "multiple", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(config.Selector))
            {
                AddGenreNames(document.QuerySelectorAll(config.Selector), names);
            }

            return names;
        }

        if (string.Equals(config.Mode, "individual", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var selector in config.Selectors.Where(selector => !string.IsNullOrWhiteSpace(selector)))
            {
                var element = document.QuerySelector(selector);
                if (element != null)
                {
                    AddGenreNames([element], names);
                }
            }

            return names;
        }

        throw new InvalidDataException($"Unsupported genres mode '{config.Mode}'. Use 'multiple' or 'individual'.");
    }

    private static void AddGenreNames(IEnumerable<IElement> elements, List<string> names)
    {
        foreach (var element in elements)
        {
            var name = element.TextContent.Trim();
            if (!string.IsNullOrWhiteSpace(name) &&
                !names.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(name);
            }
        }
    }
}
