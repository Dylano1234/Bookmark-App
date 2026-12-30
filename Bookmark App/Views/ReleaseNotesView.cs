using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Bookmark_App.Views;

public sealed class ReleaseNotesView : StackPanel
{
    // Render the repository's Markdown conventions as text, never as executable markup.
    public void SetNotes(string? notes)
    {
        Children.Clear();
        if (notes == null) return;

        foreach (var line in notes.ReplaceLineEndings("\n").Split('\n'))
        {
            var text = line.Trim();
            if (text.Length == 0) continue;

            var hashes = text.Length - text.TrimStart('#').Length;
            var heading = hashes is > 0 and <= 6 && text.Length > hashes && text[hashes] == ' ';
            var bullet = text.StartsWith("- ") || text.StartsWith("* ") || text.StartsWith("+ ");
            var indent = bullet ? Math.Min(4, (line.Length - line.TrimStart().Length) / 2) * 14 : 0;
            var row = new DockPanel { Margin = new Thickness(indent, heading && Children.Count > 0 ? 10 : 2, 0, 2) };
            if (bullet)
                row.Children.Add(new TextBlock { Text = "•", Width = 14, FontSize = 13 });

            var label = new TextBlock
            {
                FontSize = heading ? (hashes == 1 ? 17 : 14) : 13,
                FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap
            };
            if (heading && hashes == 1)
                label.SetResourceReference(TextBlock.ForegroundProperty, "Theme.Accent");
            var content = text[(heading ? hashes + 1 : bullet ? 2 : 0)..];
            var parts = content.Split("**");
            if (parts.Length % 2 == 0)
                label.Text = content;
            else
                for (var i = 0; i < parts.Length; i++)
                    label.Inlines.Add(new Run(parts[i]) { FontWeight = i % 2 == 1 ? FontWeights.Bold : label.FontWeight });

            row.Children.Add(label);
            Children.Add(row);
        }
    }
}
