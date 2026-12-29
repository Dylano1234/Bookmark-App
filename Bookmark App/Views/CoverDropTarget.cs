using Bookmark_App.Services;
using Bookmark_App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Bookmark_App.Views;

public sealed class CoverDropTarget : Border
{
    public CoverDropTarget()
    {
        AllowDrop = true;
        BorderThickness = new Thickness(2);
        SetResourceReference(BorderBrushProperty, "Theme.Accent");
        var label = new TextBlock
        {
            Text = "Drop image here", FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.White
        };
        Child = label;
        Opacity = 0;
        DragEnter += PreviewFile;
        DragOver += PreviewFile;
        DragLeave += (_, _) => Opacity = 0;
        Drop += (_, e) =>
        {
            Opacity = 0;
            e.Handled = true;
            if (GetPath(e) is not { } path) return;
            e.Effects = DragDropEffects.Copy;
            if (DataContext is ListCreationViewModel list) list.LoadCover(path);
            if (DataContext is ListItemDetailViewModel item) item.LoadCover(path);
        };
        Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
        label.IsHitTestVisible = false;
    }

    private static string? GetPath(DragEventArgs e) =>
        e.AllowedEffects.HasFlag(DragDropEffects.Copy) &&
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && CoverFile.Supports(files[0])
            ? files[0] : null;

    private void PreviewFile(object sender, DragEventArgs e)
    {
        var supported = GetPath(e) != null;
        Opacity = supported ? 1 : 0;
        e.Effects = supported ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }
}
