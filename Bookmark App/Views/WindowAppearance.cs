using Bookmark_App.Models;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace Bookmark_App.Views;

internal static class WindowAppearance
{
    private enum Attribute
    {
        ImmersiveDarkMode = 20,
        BorderColor = 34,
        CaptionColor = 35,
        TextColor = 36
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, Attribute attribute, ref int value, int size);

    public static void Apply(Window window, nint handle, Theme theme)
    {
        var bookmark = (Geometry)window.FindResource("HangingBookmark");
        var outline = new Pen(new SolidColorBrush(theme[ThemeColor.LogoOutline]), 8)
        {
            LineJoin = PenLineJoin.Round
        };
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            // Center the 142 x 178 sidebar geometry in a square system icon.
            context.DrawRectangle(Brushes.Transparent, null, new Rect(-25, -7, 192, 192));
            context.DrawGeometry(new SolidColorBrush(theme[ThemeColor.LogoFill]), outline, bookmark);
        }
        drawing.Freeze();
        window.Icon = new DrawingImage(drawing);

        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || SystemParameters.HighContrast)
            return;

        var caption = theme[ThemeColor.TitleBar];
        bool dark = 0.2126 * caption.ScR + 0.7152 * caption.ScG + 0.0722 * caption.ScB < 0.18;
        Set(Attribute.ImmersiveDarkMode, dark ? 1 : 0);
        Set(Attribute.CaptionColor, ColorRef(caption));
        Set(Attribute.TextColor, ColorRef(theme[ThemeColor.TitleBarText]));
        Set(Attribute.BorderColor, ColorRef(theme[ThemeColor.WindowBorder]));

        // Unsupported attributes retain the system appearance.
        void Set(Attribute attribute, int value) =>
            _ = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
    }

    private static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);
}
