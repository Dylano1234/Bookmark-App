# Bookmark App configuration guide

[Back to the README](README.md) · [Website scraping](#website-scraping) · [Themes and appearance](#themes-and-appearance)

Open **Settings → About → Application data folder** or paste `%LOCALAPPDATA%\BookmarkApp` into File Explorer. The paths below are relative to that folder. To reuse a configuration on another device, copy the relevant JSON files there. Google Drive sync covers the collection database.

## Website scraping

Bookmark App uses Google Chrome to load a page and a JSON file to locate item details. Install Chrome first. Start with one configuration per site and test it on a few items that share a layout.

1. Open an item's page in Chrome. Right-click its title and select **Inspect**. Look for a stable class or ID on the element containing the title. Repeat for the cover, latest chapter, and genres.
2. Copy `scrapingconfigs\template.json` to a new file such as `scrapingconfigs\example.json`. The app creates the template at startup.
3. Give the copy a descriptive `name` and replace the example selectors below with ones from the site.
4. In the item editor, choose **Scrape**, enter the page URL, select the JSON file, and click **Scrape**. You can cancel while it runs.
5. Check the imported fields before saving. In particular, verify that the latest chapter went into the maximum progress field.

### Example configuration

This example assumes a title like `<h1 class="title">Example</h1>`, a cover like `<img class="cover" src="https://example.org/cover.jpg">`, and one element per genre.

```json
{
  "name": "Example manga site",
  "fields": {
    "title": { "selector": "h1.title", "attribute": null },
    "image": { "selector": "img.cover", "attribute": "src" },
    "latestChapter": { "selector": ".latest-chapter", "attribute": null },
    "genres": {
      "mode": "multiple",
      "selector": ".genres a",
      "selectors": []
    }
  }
}
```

### Choosing selectors

The title, image, and latest chapter each use the first matching element. Set `attribute` to `null` to read its text or to a name such as `"src"` to read that attribute.

| CSS selector | What it matches |
| --- | --- |
| `#title` | An element with the ID `title` |
| `.latest-chapter` | Any element with the class `latest-chapter` |
| `h1.title` | A level-one heading with the class `title` |
| `.genres a` | Links inside a container with the class `genres` |
| `img[src]` | Images with a `src` attribute |

If the wrong title appears, narrow the selector to the item area, for example `main h1.title`. For a missing cover, check which attribute contains the actual image URL. If chapter detection fails, find an element with just the chapter number or a short label like *Chapter 42*, without dates or other numbers.

### Matching genres

Use `multiple` for every match of a single selector, as above. If the site puts genres in separate places, replace the value of `fields.genres` with this object. In `individual` mode the app takes the first match for each entry in `selectors`.

```json
{
  "mode": "individual",
  "selector": "",
  "selectors": [".primary-genre", ".secondary-genre"]
}
```

Genre names must match existing names apart from capitalization. For example, *action* matches *Action*, while *Action & Adventure* won't match *Action*. Select each genre's own element so the app receives separate names.

## Themes and appearance

Open **Settings → Appearance** to switch between Dark, Light, True Black, Midnight, and Sakura. Try changing the interface scale or disabling smooth scrolling here. Turn off **Show item status gradient** for border-only status colors. The list card watermark and status counts have separate switches.

Use the double chevron in the sidebar to hide or restore labels. Hover over the shortcuts for details. The app remembers your preferences locally in `appsettings.json`.

### Custom themes

Bookmark App creates `themes.json` on first launch. Each top-level key names a palette. Close the app and back up the file before editing.

1. Copy an existing palette under a unique name, or use the compact example below. To keep the presets, insert just the `"Ocean": { ... }` entry inside the existing outer braces, separated from the previous entry by a comma.
2. Use `#RRGGBB` colors. Save the file, restart the app, and select **Ocean** under **Settings → Appearance**.

```json
{
  "Ocean": {
    "Background": "#102030",
    "Surface": "#183040",
    "Accent": "#78DCE8",
    "StatusInProgressText": "#A8F0FF"
  }
}
```

Replacing the entire file with this example leaves only Ocean in the picker. Missing colors generally inherit from the matching built-in theme or from Dark for new names.

| Area | Palette keys |
| --- | --- |
| Inputs and buttons | `EditField` colors text boxes and dropdowns independently of `Button`. |
| Status filters | `StatusAllText`, `StatusInProgressText`, `StatusCompletedText`, `StatusOnHoldText`, `StatusDroppedText`, and `StatusPlanningText` color labels and selection borders. Missing values use `Text` unless a legacy `StatusText` override applies. |
| Sidebar and app icon | `LogoFill` and `LogoOutline` color the bookmark. |
| Missing covers | `PlaceholderBackground`, `PlaceholderFill`, and `PlaceholderOutline` color the background and bookmark. The list watermark stays translucent black. |
| Windows 11 frame | `TitleBar`, `TitleBarText`, and `WindowBorder` default to `Sidebar`, `Text`, and `Border` respectively. |

### Restoring default themes

If the file is invalid, the app warns you and loads the defaults without overwriting your work. Check for duplicate names, unknown keys, invalid colors, and misplaced commas. To regenerate all five presets, rename `themes.json` and restart.
