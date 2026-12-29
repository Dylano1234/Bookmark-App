using System.Windows;
using System.Windows.Controls;

namespace Bookmark_App.Views;

internal static class MenuActions
{
    internal static MenuItem Entry(string label, Action? action = null)
    {
        var entry = new MenuItem { Header = label };
        entry.SetResourceReference(FrameworkElement.StyleProperty, "ActionMenuEntry");
        if (action != null)
            entry.Click += (_, _) => Run(() => { action(); return Task.CompletedTask; });
        return entry;
    }

    internal static MenuItem Delete(string label, Func<Task> action)
    {
        var entry = Entry(label);
        entry.SetResourceReference(Control.ForegroundProperty, "Theme.Danger");
        entry.Click += (_, _) => Run(action);
        return entry;
    }

    private static async void Run(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { AppDialog.Show(ex.Message, "Action failed", MessageBoxImage.Error); }
    }
}
