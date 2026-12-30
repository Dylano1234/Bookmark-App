using System.Net.Http;
using System.Text.Json;

namespace Bookmark_App.Services;

internal static class ReleaseCheck
{
    internal const string Repository = "https://github.com/Dylano1234/Bookmark-App";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };
    internal static Version Installed => new(typeof(ReleaseCheck).Assembly.GetName().Version!.ToString(3));

    internal static bool ShouldNotify(Version release, Version installed, string? dismissed, bool startup) =>
        release > installed && (!startup || !Version.TryParse(dismissed, out var skipped) || release > skipped);

    internal sealed record Release(Version Version, string Url, string? Notes);

    internal static async Task<Release> LatestAsync() => Parse(await FetchAsync("/latest"));

    private static async Task<string> FetchAsync(string suffix)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/repos/Dylano1234/Bookmark-App/releases{suffix}");
        request.Headers.UserAgent.ParseAdd($"Bookmark-App/{Installed}");
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    internal static Release Parse(string response)
    {
        using var json = JsonDocument.Parse(response);
        return ReadRelease(json.RootElement) ?? throw new JsonException("Unrecognized release version.");
    }

    private static Release? ReadRelease(JsonElement item)
    {
        if (!item.TryGetProperty("tag_name", out var name) || name.ValueKind != JsonValueKind.String)
            return null;
        var tag = name.GetString();
        if (tag == null || !Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            return null;
        var notes = item.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String
            ? body.GetString()?.Trim() : null;
        return new Release(version, $"{Repository}/releases/tag/{Uri.EscapeDataString(tag)}",
            string.IsNullOrEmpty(notes) ? null : notes);
    }

    internal static async Task<string?> ChangelogAsync(Release latest, Version installed)
    {
        var releases = new Dictionary<Version, Release> { [latest.Version] = latest };
        try
        {
            const int pageSize = 100;
            for (var page = 1; ; page++)
            {
                using var json = JsonDocument.Parse(await FetchAsync($"?per_page={pageSize}&page={page}"));
                AddReleases(json.RootElement, releases, installed, latest.Version);
                if (json.RootElement.GetArrayLength() < pageSize) break;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // A failed history request shouldn't prevent the update notification.
            return $"# v{latest.Version}\n{latest.Notes ?? "No release notes provided."}\n\nEarlier release notes could not be loaded.";
        }

        return FormatChangelog(releases.Values);
    }

    internal static void AddReleases(JsonElement page, Dictionary<Version, Release> releases,
        Version installed, Version latest)
    {
        if (page.ValueKind != JsonValueKind.Array) throw new JsonException("Invalid release history.");
        foreach (var item in page.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                item.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True ||
                item.TryGetProperty("prerelease", out var preview) && preview.ValueKind == JsonValueKind.True)
                continue;

            if (ReadRelease(item) is { } release && release.Version > installed && release.Version <= latest)
                releases.TryAdd(release.Version, release);
        }
    }

    internal static string? FormatChangelog(ICollection<Release> releases) =>
        releases.Count == 1 ? releases.Single().Notes :
        string.Join("\n\n", releases.OrderByDescending(r => r.Version)
            .Select(r => $"# v{r.Version}\n{r.Notes ?? "No release notes provided."}"));
}
