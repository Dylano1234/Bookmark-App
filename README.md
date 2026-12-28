## Bookmark App

A desktop application for managing bookmarks and personal collections of media, such as manga, books, and TV shows.

The application allows users to organize their collections into lists, track their progress, assign ratings, and manage additional information about individual items.

It is developed using C# and WPF, with SQLite for local data storage and Google Drive integration for cloud synchronization.

## Features
- Collection management: Create and manage lists containing different types of media.
- Progress tracking: Track progress for individual items using numerical values.
- Ratings: Assign ratings to items.
- Genres: Organize items using genres and assign multiple genres to an item.
- Cover images: Store images associated with individual items.
- Additional information: Store information such as release schedules or other user-defined text.
- Local database: Store application data locally using SQLite.
- Cloud synchronization: Synchronize application data between devices using Google Drive.
- Scraping: Insert a link and a custom JSON config to automatically insert data from a website into a new item.

## Screenshots
### Home view  

<img width="1919" height="1007" alt="image" src="https://github.com/user-attachments/assets/8c6864a9-7027-46ae-910c-d128e6fc7f79" />


### List view  

<img width="1919" height="1008" alt="image" src="https://github.com/user-attachments/assets/530a9479-3947-44c1-aa17-49cfbb795cea" />


### Detail view  

<img width="1919" height="1007" alt="image" src="https://github.com/user-attachments/assets/74c93347-d7aa-4fd2-ac9b-1f73369c8ef1" />


## Cloud Synchronization

The application supports synchronization between devices using Google Drive.

Application data is stored locally in an SQLite database and can be synchronized between devices through Google Drive. The application automatically uploads data to the cloud using a 20 second debounced timer. This means that the timer resets if you make multiple changes within 20 seconds to prevent uploading too frequently.

The synchronization functionality allows users to maintain their collection across multiple installations of the application.
It is advised to keep only one instance of the application open at a time. If not, you could end up overwriting progress with an older state since the application currently only checks for new data once on startup.

A Google account is required to use the cloud synchronization functionality.

Note: Synchronization requires an internet connection and access to Google Drive.
Note 2: Scraping configurations are not included in the cloud synchronization.

## Scraping Configuration files

To make use of the scraping feature, you'll have to make your own configurations for each website you want to grab data from. The application comes with a template.json file that contains the fields needed for the feature.  
<img width="254" height="283" alt="image" src="https://github.com/user-attachments/assets/0276e17e-479c-49ff-8eb5-bfe8949d2ee9" />  
This automatically generated `template.json` is located in:
  
```text
C:\Users\<user>\AppData\Local\BookmarkApp\scrapingconfigs
```

All user-created configuration files should also be stored here.

### Configuration Structure

The configuration consists of two main parts:

- **name:** The name of the configuration. This is displayed when selecting a configuration in the application.
- **fields:** Contains the selectors and extraction settings used to retrieve information from the website.

Each field contains two properties:

- **selector:** A CSS selector used to locate the HTML element containing the information you want to extract.
- **attribute:** Determines what information is extracted from the selected element. When set to `null`, the application retrieves the element's text content. When set to an attribute name, such as `"src"`, the application retrieves that attribute's value instead.

For example, the following configuration retrieves the text from an element with the class `title` and the image URL from an element with the class `cover`.

```json
"title": {
    "selector": ".title",
    "attribute": null
},
"image": {
    "selector": ".cover",
    "attribute": "src"
}
```

### CSS Selectors

Selectors use standard CSS selector syntax. These can be obtained by inspecting the website's HTML using your browser's developer tools.

Some commonly used selectors:

| Selector | Description |
|---|---|
| `.classname` | Selects elements with a specific class. |
| `#id` | Selects an element with a specific ID. |
| `div` | Selects all elements with the specified tag. |
| `div.classname` | Selects div elements with a specific class. |
| `a[href]` | Selects anchor elements containing an href attribute. |
| `img[src]` | Selects image elements containing a src attribute. |

Selectors can also be combined to narrow down which elements are selected.

### Finding the Right Elements

Sometimes a selector that appears to be correct doesn't return the expected information. This can happen when the selected element doesn't actually contain the information you're looking for, even if it appears to be related to it.

If this happens, try inspecting other elements on the page that contain the same information. Websites sometimes display the same information in multiple places, but the underlying HTML structure can differ.

For example, if the selector for a chapter number doesn't produce any data, look for another element elsewhere on the page that also displays the latest chapter number. You may find an element with a simpler or more suitable HTML structure.

The goal is to find an element that reliably contains the information you want to extract, rather than necessarily selecting the element that initially looks like the most obvious choice.

### Genre Extraction

Unlike the other fields, genres have two different extraction modes. The mode determines how the application retrieves genres.

**Multiple**

Uses one selector to retrieve all matching elements. This is useful when all genres share the same HTML structure.

```json
"genres": {
    "mode": "multiple",
    "selector": ".genre",
    "selectors": []
}
```

**Individual**

Uses a separate selector for each genre. This is useful when genres have different HTML structures or cannot be selected using one common selector.

```json
"genres": {
    "mode": "individual",
    "selector": "",
    "selectors": [
        ".genre-1",
        ".genre-2",
        ".genre-3"
    ]
}
```

Only the selectors belonging to the selected mode are used.

### Genre Matching

Extracted genres are matched against the application's built-in genres by name. This means that the names must match exactly for a genre to be applied to an item.

For example, if the website uses "Action & Adventure" but the application has "Action", the genre will not be applied because the names differ.

If a genre isn't being applied despite being extracted correctly, check whether its name matches one of the application's built-in genres.

### Creating Your Own Configuration

1. Open the website you want to scrape.
2. Use your browser's developer tools to inspect the HTML and find the elements containing the information you need.
3. Create a new JSON file using the configuration template as a starting point.
4. Give the configuration a descriptive name.
5. Fill in the appropriate selectors and extraction attributes.
6. Save the JSON file in the scraping configurations folder.

You can now select your configuration in the application when scraping a URL from that website.

## Appearance settings

Use the double chevron at the top of the sidebar to show or hide the labels beside the circular shortcuts. Hover over a shortcut or the sync indicator for details. The app remembers the sidebar layout on this device.

Open the sidebar cog to choose a theme, hide the watermark on list cards, or turn off the item status gradient for border-only status colors. Changes apply immediately and are saved locally in `%LOCALAPPDATA%\BookmarkApp\appsettings.json`.

Bookmark App creates `%LOCALAPPDATA%\BookmarkApp\themes.json` at startup if it is missing. It starts with Dark, Light, True Black, Midnight and Sakura. To add a theme, copy a palette inside the file, give it a unique name and edit the hex colors. Restart the app to reload the file. Omitted colors inherit the matching preset for built-in names and Dark for other names.

Editable text boxes and dropdowns use `EditField` throughout the app. Read-only item fields use `DetailField`. Each border matches its field’s resting background. Both colors are independent of `Button`.

On Windows 11, `TitleBar`, `TitleBarText` and `WindowBorder` customize the native window frame. If omitted, they inherit `Sidebar`, `Text` and `Border` respectively. The window icon shares the sidebar bookmark colors.

The sidebar bookmark uses `LogoFill` and `LogoOutline`. Empty covers use `PlaceholderBackground`. The item bookmark uses `PlaceholderFill` and `PlaceholderOutline`. The list watermark stays translucent black across themes. Older files can add these keys without regenerating the file.

For example, this entry can be added inside the outer JSON object, separated from the previous theme by a comma.

```json
"Ocean": {
  "Background": "#102030",
  "Surface": "#183040",
  "Accent": "#78DCE8"
}
```

If the file is invalid, the app warns you and uses the five defaults without replacing your file. To regenerate the original palettes, rename the file and restart. Custom themes from the old database editor are backed up in a separate `legacy-themes-*.json` file in the same folder. Copy any entries you want to keep using into `themes.json`.
