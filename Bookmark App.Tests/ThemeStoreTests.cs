using Bookmark_App.DataAccess;
using Microsoft.Data.Sqlite;
using Bookmark_App.Models;
using Bookmark_App.Settings;
using System.Text.Json;

namespace Bookmark_App.Tests;

public sealed class ThemeStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void StatusLabelsDefaultToTextAndAllowIndependentOverrides()
    {
        foreach (var preset in BuiltInThemes.All)
            foreach (var key in ThemeColors.StatusForegrounds)
                Assert.Equal(preset[ThemeColor.Text], preset[key]);

        File.WriteAllText(_path, """
            { "Sakura": { "StatusText": "#FFFFFF", "StatusOnHoldText": "#123456" },
              "Custom": { "StatusText": "#112233" } }
            """);
        var themes = ThemeStore.LoadOrCreate(_path);
        Assert.Equal(themes[0][ThemeColor.Text], themes[0][ThemeColor.StatusCompletedText]);
        Assert.Equal("#123456", ThemeColors.ToHex(themes[0][ThemeColor.StatusOnHoldText]));
        Assert.Equal("#112233", ThemeColors.ToHex(themes[1][ThemeColor.StatusAllText]));
    }

    [Fact]
    public void FirstRunWritesAllFivePalettesAndReloadsTheirColors()
    {
        ThemeStore.LoadOrCreate(_path);
        var loaded = ThemeStore.LoadOrCreate(_path);
        Assert.Equal(new[] { "Dark", "Light", "True Black", "Midnight", "Sakura" }, loaded.Select(t => t.Name));
        foreach (var (expected, actual) in BuiltInThemes.All.Zip(loaded))
            foreach (var info in ThemeColors.All)
                Assert.Equal(expected[info.Group], actual[info.Group]);
    }

    [Fact]
    public void WindowColorsDefaultToPaletteAndAcceptIndependentOverrides()
    {
        File.WriteAllText(_path, """
            {
                "Legacy": { "Sidebar": "#010203", "Text": "#040506", "Border": "#070809" },
                "Sakura": { "TitleBar": "#112233", "TitleBarText": "#445566", "WindowBorder": "#778899" }
            }
            """);
        var themes = ThemeStore.LoadOrCreate(_path);
        foreach (var theme in BuiltInThemes.All.Append(themes[0]))
        {
            Assert.Equal(theme[ThemeColor.Sidebar], theme[ThemeColor.TitleBar]);
            Assert.Equal(theme[ThemeColor.Text], theme[ThemeColor.TitleBarText]);
            Assert.Equal(theme[ThemeColor.Border], theme[ThemeColor.WindowBorder]);
        }
        Assert.Equal("#112233", ThemeColors.ToHex(themes[1][ThemeColor.TitleBar]));
        Assert.Equal("#445566", ThemeColors.ToHex(themes[1][ThemeColor.TitleBarText]));
        Assert.Equal("#778899", ThemeColors.ToHex(themes[1][ThemeColor.WindowBorder]));
        Assert.Equal("#F3E1E7", ThemeColors.ToHex(themes[1][ThemeColor.Sidebar]));
    }

    [Fact]
    public void EditedFileControlsAvailableThemesAndOmittedColorsUseDark()
    {
        const string json = """{"Ocean":{"Background":"#123456"},"Forest":{"Text":"#abcdef"}}""";
        File.WriteAllText(_path, json);
        var themes = ThemeStore.LoadOrCreate(_path);
        Assert.Equal(new[] { "Ocean", "Forest" }, themes.Select(t => t.Name));
        Assert.Equal("#123456", ThemeColors.ToHex(themes[0][ThemeColor.Background]));
        Assert.Equal(Theme.CreateDark()[ThemeColor.Text], themes[0][ThemeColor.Text]);
        Assert.Equal(json, File.ReadAllText(_path));
    }

    [Fact]
    public void MigrationPreservesOnlyCustomColorsAndRetiresTheTableOnce()
    {
        SQLitePCL.Batteries.Init();
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE themes (id INTEGER, name TEXT, is_builtin INTEGER, secondary_text TEXT);
            INSERT INTO themes VALUES (1, 'Dark', 1, '#AAAAAA'), (2, 'Custom', 0, '#123456');
            """;
        command.ExecuteNonQuery();
        DatabaseInitializer.RemoveLegacyThemes(connection, _path);
        DatabaseInitializer.RemoveLegacyThemes(connection, _path);
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE name = 'themes'";
        Assert.Null(command.ExecuteScalar());
        var custom = Assert.Single(ThemeStore.LoadOrCreate(_path));
        Assert.Equal("Custom", custom.Name);
        Assert.Equal("#123456", ThemeColors.ToHex(custom[ThemeColor.SecondaryText]));
    }

    [Fact]
    public void OlderPresetsInheritArtworkAndRespectExplicitOverrides()
    {
        const string json = """{"Sakura":{"LogoFill":"#112233"},"Midnight":{}}""";
        File.WriteAllText(_path, json);
        var themes = ThemeStore.LoadOrCreate(_path);
        Assert.Equal("#112233", ThemeColors.ToHex(themes[0][ThemeColor.LogoFill]));
        Assert.Equal("#AB8094", ThemeColors.ToHex(themes[0][ThemeColor.PlaceholderOutline]));
        Assert.Equal("#507FED", ThemeColors.ToHex(themes[1][ThemeColor.LogoFill]));
        Assert.Equal("#294DA7", ThemeColors.ToHex(themes[1][ThemeColor.LogoOutline]));
        Assert.Equal(json, File.ReadAllText(_path));
    }

    [Fact]
    public void FieldColorsAreIndependentOfButtonAndEachOther()
    {
        File.WriteAllText(_path, """{"Dark":{"Button":"#010203","EditField":"#112233"},"Light":{"DetailField":"#abcdef"}}""");
        var themes = ThemeStore.LoadOrCreate(_path);
        Assert.Equal("#112233", ThemeColors.ToHex(themes[0][ThemeColor.EditField]));
        Assert.Equal("#404040", ThemeColors.ToHex(themes[0][ThemeColor.DetailField]));
        Assert.Equal("#D6D6D6", ThemeColors.ToHex(themes[1][ThemeColor.EditField]));
        Assert.Equal("#ABCDEF", ThemeColors.ToHex(themes[1][ThemeColor.DetailField]));
    }

    [Fact]
    public void LegacyFieldOutlineDoesNotPreventLoadingFieldColors()
    {
        File.WriteAllText(_path, """{"Dark":{"FieldOutline":"#151515","EditField":"#112233"}}""");
        var theme = Assert.Single(ThemeStore.LoadOrCreate(_path));
        Assert.Equal("#112233", ThemeColors.ToHex(theme[ThemeColor.EditField]));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"Dark":{},"dark":{}}""")]
    [InlineData("""{"Broken":{"Text":"oops"}}""")]
    public void InvalidFilesArePreserved(string json)
    {
        File.WriteAllText(_path, json);
        Assert.Throws<JsonException>(() => ThemeStore.LoadOrCreate(_path));
        Assert.Equal(json, File.ReadAllText(_path));
    }

    [Fact]
    public void OlderSettingsDefaultToVisibleAndAppearancePreferencesRoundTrip()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("{}")!;
        Assert.True(settings.ShowListWatermark);
        Assert.False(settings.IsSidebarCollapsed);
        settings.IsSidebarCollapsed = true;
        Assert.True(settings.ShowStatusGradient);
        settings.ShowStatusGradient = false;
        settings.ShowListWatermark = false;
        settings.SelectedTheme = "Sakura";
        var loaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.False(loaded.ShowListWatermark);
        Assert.False(loaded.ShowStatusGradient);
        Assert.True(loaded.IsSidebarCollapsed);
        Assert.Equal("Sakura", loaded.SelectedTheme);
    }
}
