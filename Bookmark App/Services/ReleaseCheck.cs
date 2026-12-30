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

    internal static async Task<Release> LatestAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://api.github.com/repos/Dylano1234/Bookmark-App/releases/latest");
        request.Headers.UserAgent.ParseAdd($"Bookmark-App/{Installed}");
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync());
    }

    internal static Release Parse(string response)
    {
        using var json = JsonDocument.Parse(response);
        var tag = json.RootElement.GetProperty("tag_name").GetString();
        if (tag == null || !Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            throw new JsonException("Unrecognized release version.");
        var notes = json.RootElement.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String
            ? body.GetString()?.Trim() : null;
        return new Release(version, $"{Repository}/releases/tag/{Uri.EscapeDataString(tag)}",
            string.IsNullOrEmpty(notes) ? null : notes);
    }
}
