# Bookmark App

Track what you're reading, watching, or playing on Windows. Give each collection its own vocabulary, from chapters in a manga list to episodes in a TV list. Update progress and ratings right on the cards, or open an item to edit its cover, genres, link, and release schedule.

[Download the latest release](https://github.com/Dylano1234/Bookmark-App/releases/latest) · [Set up website scraping](GUIDE.md#website-scraping) · [Customize themes](GUIDE.md#themes-and-appearance)

![A manga list with covers, status counts, ratings, and chapter progress](docs/screenshots/list.png)

## Get started

1. Press **Ctrl+Shift+N** to create a list. Under **Display names**, try changing *Progress* to *Chapters* and *In Progress* to *Reading*.
2. Open the list and press **Ctrl+N** to add an item. Enter the details yourself or use **Scrape** with a URL and a [site configuration](GUIDE.md#website-scraping).
3. Drag a cover image into the editor and press **Ctrl+S** to save. As you read, use **+** on the card to record another chapter.

Your collection lives in a local SQLite database. You can use the app offline without a Google account.

![Item editor with a cover, genres, rating, and chapter progress](docs/screenshots/editor.png)

## What's new in 2.0.0

- **Lists and cards.** Edit a list from its own page, customize field and status names per list, and change ratings directly on cards. Unrated items have a distinct display. Hover over **+** to see what it increments.
- **Search and filtering.** Press **Ctrl+F** to search by title, combine genre and status filters, and see counts beside each status. An empty list offers to add an item. A search with no matches offers to clear filters.
- **Navigation.** Collapse the sidebar with the double chevron, right-click lists and cards for actions, and move through history with **Alt+Left**, **Alt+Right**, or your mouse's side buttons. Keyboard focus is easier to see, and **Esc** closes most dialogs.
- **Editing.** Items open ready to edit. The redesigned editors support cover drops, clearer validation, improved numeric inputs, and warnings for unsaved changes. You can follow scraping progress and cancel an import.
- **Appearance.** Choose from five themes or [make your own in JSON](GUIDE.md#custom-themes). Themed dialogs, menus, scrollbars, and window controls now share the same palette. Adjust interface scale from 70% to 120% and toggle smooth scrolling, card watermarks, status gradients, and counts.
- **List preferences.** In **Settings → Lists**, choose a default sort order and page size, remember filters separately for each list, or reopen your last list at startup.
- **Sync.** Check backup details, download manually, and compare conflicting versions before choosing one. Pending progress changes are saved before you navigate, sync, or exit.
- **Updates.** The app checks GitHub for releases and groups missed release notes by version. Press **Ctrl+,** and open **About** for the shortcut list, repository, and application data folder.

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
