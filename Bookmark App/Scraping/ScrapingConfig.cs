using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bookmark_App.Scraping;

public sealed class ScrapingConfig
{
    public string Name { get; init; } = string.Empty;
    public ScrapingConfigFields Fields { get; init; } = new();

    public static ScrapingConfig Load(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new InvalidOperationException("Select a scraping config before scraping.");
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("The selected scraping config file could not be found.", filePath);
        }

        var json = File.ReadAllText(filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("The scraping config file is empty or invalid.");
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        JsonElement? fieldsElement = null;

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, "fields", StringComparison.OrdinalIgnoreCase))
                {
                    fieldsElement = property.Value;
                    break;
                }
            }
        }

        if (fieldsElement is not { ValueKind: JsonValueKind.Object } fields ||
            !fields.EnumerateObject().Any(field =>
                string.Equals(field.Name, "title", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(field.Name, "image", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(field.Name, "latestChapter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(field.Name, "genres", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException(
                "The scraping config must contain at least one field from the template (title, image, latestChapter, or genres).");
        }

        var config = root.Deserialize<ScrapingConfig>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        return config ?? throw new InvalidDataException("The scraping config file is empty or invalid.");
    }
}

public sealed class ScrapingConfigFields
{
    public ScrapingFieldConfig Title { get; init; } = new();
    public ScrapingFieldConfig Image { get; init; } = new();
    public ScrapingFieldConfig LatestChapter { get; init; } = new();
    public ScrapingGenresConfig Genres { get; init; } = new();
}

public class ScrapingFieldConfig
{
    public string Selector { get; init; } = string.Empty;
    public string? Attribute { get; init; }
}

public sealed class ScrapingGenresConfig : ScrapingFieldConfig
{
    public string Mode { get; init; } = "multiple";

    [JsonPropertyName("selectors")]
    public List<string> Selectors { get; init; } = [];
}
