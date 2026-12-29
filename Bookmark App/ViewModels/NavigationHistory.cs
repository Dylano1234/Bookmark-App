using Bookmark_App.Models;

namespace Bookmark_App.ViewModels;

internal enum Screen { Home, List, Settings, ListEditor, ItemEditor, Scraping }

internal sealed record Destination(Screen Screen, int? ListId = null, int? ItemId = null,
    int Page = 1, ItemStatus Status = ItemStatus.All, int GenreId = -1,
    string? Sort = null, string? Search = null);

internal sealed class NavigationHistory
{
    private const int Capacity = 20;
    private readonly List<Destination> entries = [new(Screen.Home)];
    private int index;
    internal Destination Current => entries[index];

    internal void Reset(Destination current)
    {
        entries.Clear();
        entries.Add(current);
        index = 0;
    }

    internal void Visit(Destination next)
    {
        if (next == Current) return;
        DiscardForward();
        entries.Add(next);
        if (entries.Count > Capacity)
            entries.RemoveAt(0);
        else
            index++;
    }

    internal void UpdatePage(Destination page)
    {
        if (Current.Screen == Screen.List && Current.ListId == page.ListId)
            entries[index] = page;
    }

    private void DiscardForward() => entries.RemoveRange(index + 1, entries.Count - index - 1);

    // Closing a modal returns to its parent without adding another copy of that page.
    internal void Dismiss(Screen screen, bool committed = false)
    {
        if (Current.Screen != screen || index == 0) return;
        index--;
        if (committed) DiscardForward();
    }

    internal void RemoveList(int id) => RemoveWhere(entry => entry.ListId == id);

    internal void RemoveItem(int listId, int id) =>
        RemoveWhere(entry => entry.ListId == listId && entry.ItemId == id);

    private void RemoveWhere(Predicate<Destination> match)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (!match(entries[i])) continue;
            entries.RemoveAt(i);
            if (i <= index) index--;
        }
        if (index < 0) Reset(new(Screen.Home));
    }

    internal void Move(bool forward, Func<Destination, bool> restore)
    {
        int step = forward ? 1 : -1;
        while (index + step >= 0 && index + step < entries.Count)
        {
            var next = entries[index + step];
            if (next != Current && restore(next))
            {
                index += step;
                return;
            }

            // Skip missing destinations without consuming another click.
            entries.RemoveAt(index + step);
            if (!forward) index--;
        }
    }
}
