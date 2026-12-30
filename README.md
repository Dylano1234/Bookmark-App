# Bookmark App

Track what you're reading, watching, or playing on Windows. Give each collection its own vocabulary, from chapters in a manga list to episodes in a TV list. Update progress and ratings right on the cards, or open an item to edit its cover, genres, link, and release schedule.

[Download the latest release](https://github.com/Dylano1234/Bookmark-App/releases/latest) · [Release notes](https://github.com/Dylano1234/Bookmark-App/releases) · [Set up website scraping](GUIDE.md#website-scraping) · [Customize themes](GUIDE.md#themes-and-appearance)

![A manga list with covers, status counts, ratings, and chapter progress](docs/screenshots/list.png)

## Get started

1. Press **Ctrl+Shift+N** to create a list. Under **Display names**, try changing *Progress* to *Chapters* and *In Progress* to *Reading*.
2. Open the list and press **Ctrl+N** to add an item. Enter the details yourself or use **Scrape** with a URL and a [site configuration](GUIDE.md#website-scraping).
3. Drag a cover image into the editor and press **Ctrl+S** to save. As you read, use **+** on the card to record another chapter.

Your collection lives in a local SQLite database. You can use the app offline without a Google account.

![Item editor with a cover, genres, rating, and chapter progress](docs/screenshots/editor.png)

## Features

- **Custom lists** — Organize manga, books, shows, and games into separate collections. Give each list its own labels, such as *Reading* and *Chapters* or *Watching* and *Episodes*.
- **Progress and ratings** — Track current and maximum progress, set how much each click of **+** adds, and rate items out of 10 directly on their cards.
- **Item details** — Save links, genres, and release schedules. Choose a cover from a file, paste it from the clipboard, or drag it into the editor.
- **Website imports** — Use a URL and a [scraping configuration](GUIDE.md#website-scraping) to fill in the title, cover, genres, and latest chapter. Review the details before saving.
- **Search and filters** — Search by title, filter by genre and status, and sort by title, rating, progress, or status. Remember filters for each list and reopen the last one at startup.
- **Navigation** — Collapse the sidebar, right-click lists and cards for quick actions, or move back and forward with your mouse's side buttons. Find keyboard shortcuts under **Settings → About**.
- **Offline access and optional sync** — Keep your collection on your PC or [sync it between devices](#sync-between-devices) through Google Drive.
- **Appearance** — Pick one of five built-in themes or [create your own](GUIDE.md#custom-themes). Scale the interface from 70% to 120% and toggle smooth scrolling, watermarks, status gradients, and item counts.

![Appearance settings with Midnight selected and all five themes visible](docs/screenshots/appearance.png)

## Sync between devices

Open **Settings → Account** and select **Log in** to connect Google Drive. With automatic sync enabled, the app schedules an upload 20 seconds after your last change. Each new change restarts the timer.

Hover over the sidebar sync indicator for a quick check. **Account** shows the last local change, last successful sync, backup details, and current device. You can also choose **Upload now** or **Download now**.

**When switching devices**, let the first device finish uploading before you open the app on the second. If it's already open there, check for newer data with **Download now** before editing. If a conflict appears, compare the device and timestamps carefully. Choosing one database replaces the other copy. Changes aren't merged.

Settings, themes, and scraping configurations stay on each device. See the [guide](GUIDE.md) for file locations and setup instructions.

## Run from source

Bookmark App uses C# and WPF. On Windows with the .NET 10 SDK installed, run these commands from the repository root.

```powershell
dotnet run --project "Bookmark App/Bookmark App.csproj"
dotnet test "Bookmark App.slnx"
```

Scraping requires Google Chrome. For Google Drive sign-in, place your Google OAuth desktop client file named `client_secret.json` beside the built executable. Keep that file out of source control.
