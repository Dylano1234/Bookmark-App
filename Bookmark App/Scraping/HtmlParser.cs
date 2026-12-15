using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bookmark_App.Models;
using Microsoft.Playwright;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace Bookmark_App.Scraping;

public class HtmlParser
{
    public async Task<(ListItem Item, bool ImageInaccessible, decimal? ProgressMax, bool ChapterNumberUnparsed)> ParseAsync(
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
            try
            {
                var coverUri = new Uri(pageUri, coverUrl);
                coverImage = await browserService.DownloadImageAsync(coverUri.ToString(), pageUri.ToString());
            }
            catch (Exception ex) when (
                ex is UriFormatException or
                InvalidOperationException or
                HttpRequestException or
                PlaywrightException)
            {
                imageInaccessible = true;
            }
        }

        var item = new ListItem
        {
            title = NormalizeWhitespace(GetFieldValue(document, config.Fields.Title)),
            genres = new ObservableCollection<Genre>(matchingGenres),
            coverImage = coverImage
        };

        var latestChapter = GetFieldValue(document, config.Fields.LatestChapter);
        var progressMax = TryGetLatestChapter(latestChapter);
        var chapterNumberUnparsed = !string.IsNullOrWhiteSpace(latestChapter) && !progressMax.HasValue;
        if (progressMax.HasValue)
        {
            item.progressMax = progressMax.Value;
        }

        return (item, imageInaccessible, progressMax, chapterNumberUnparsed);
    }

    private static decimal? TryGetLatestChapter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var chapterMatch = Regex.Match(
            value,
            @"\b(?:chapter|episode|chapters?|episodes?|ch\.?)\b\s*[:#.-]?\s*(?<number>[0-9]+(?:[.,][0-9]+)*)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (chapterMatch.Success)
        {
            var numberText = chapterMatch.Groups["number"].Value;
            return ParseChapterNumber(numberText);
        }

        var numberMatches = Regex.Matches(value, @"[0-9]+(?:[.,][0-9]+)*", RegexOptions.CultureInvariant);
        if (numberMatches.Count == 0)
        {
            return null;
        }

        var fallbackNumberText = numberMatches[^1].Value;
        return ParseChapterNumber(fallbackNumberText);
    }

    private static decimal? ParseChapterNumber(string numberText)
    {
        var lastComma = numberText.LastIndexOf(',');
        var lastPeriod = numberText.LastIndexOf('.');
        string normalizedNumber;

        if (lastComma >= 0 && lastPeriod >= 0)
        {
            var decimalSeparator = Math.Max(lastComma, lastPeriod);
            var integerPart = Regex.Replace(numberText[..decimalSeparator], "[^0-9]", string.Empty);
            var fractionalPart = Regex.Replace(numberText[(decimalSeparator + 1)..], "[^0-9]", string.Empty);
            normalizedNumber = $"{integerPart}.{fractionalPart}";
        }
        else if (lastComma >= 0)
        {
            var trailingDigits = numberText.Length - lastComma - 1;
            normalizedNumber = trailingDigits == 3 || numberText.Count(character => character == ',') > 1
                ? numberText.Replace(",", string.Empty, StringComparison.Ordinal)
                : numberText.Replace(',', '.');
        }
        else if (numberText.Count(character => character == '.') > 1 &&
                 numberText.Split('.').Skip(1).All(group => group.Length == 3))
        {
            normalizedNumber = numberText.Replace(".", string.Empty, StringComparison.Ordinal);
        }
        else
        {
            normalizedNumber = numberText;
        }

        return decimal.TryParse(
            normalizedNumber,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var chapterNumber) && chapterNumber >= 0
            ? chapterNumber
            : null;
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
