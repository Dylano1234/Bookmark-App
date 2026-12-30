using System.Text.Json;

namespace Bookmark_App.Models;

// Only overrides are stored. Enum names and sort keys remain stable across lists.
public sealed class ListLabels
{
    private readonly Dictionary<string, string> overrides = new();
    public string Progress => Override(nameof(Progress)) ?? "Progress";
    public string IncrementProgress => $"Increment {Progress}";
    public string CurrentProgress => $"Current {Override(nameof(Progress)) ?? "progress"}";
    public string MaxProgress => $"Max {Override(nameof(Progress)) ?? "progress"}";

    public string? Override(string key) => overrides.GetValueOrDefault(key);

    public void Set(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) overrides.Remove(key);
        else overrides[key] = value.Trim();
    }

    public string Status(ItemStatus status) => Override(status.ToString()) ?? DefaultStatus(status);

    public static string DefaultStatus(ItemStatus status) => status switch
    {
        ItemStatus.InProgress => "In Progress",
        ItemStatus.OnHold => "On Hold",
        _ => status.ToString()
    };

    public string SortLabel(string key) => key switch
    {
        "Progress Ascending" => $"{Progress} Ascending",
        "Progress Descending" => $"{Progress} Descending",
        _ => key
    };

    internal string? ToJson() => overrides.Count == 0 ? null : JsonSerializer.Serialize(overrides);

    internal static ListLabels FromJson(string? json)
    {
        var labels = new ListLabels();
        if (!string.IsNullOrWhiteSpace(json) &&
            JsonSerializer.Deserialize<Dictionary<string, string>>(json) is { } values)
            foreach (var (key, value) in values)
                labels.Set(key, value);
        return labels;
    }
}
