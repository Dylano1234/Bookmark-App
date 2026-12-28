using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bookmark_App.Views;

internal sealed class StatusFade : IMultiValueConverter
{
    public static StatusFade Instance { get; } = new();
    private readonly Dictionary<(Color, Color), ImageBrush> gradients = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is not [SolidColorBrush status, SolidColorBrush surface])
            return Brushes.Transparent;

        // Share gradients across cards, bounding memory as the user switches palettes.
        var key = (Status: status.Color, Surface: surface.Color);
        if (!gradients.TryGetValue(key, out var gradient))
        {
            if (gradients.Count >= 16)
                gradients.Clear();
            gradients[key] = gradient = CreateGradient(key.Status, key.Surface);
        }
        return gradient;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static ImageBrush CreateGradient(Color status, Color surface)
    {
        const int width = 640, height = 160;
        var pixels = new byte[width * height * 4];
        var random = new Random(42);

        for (int x = 0; x < width; x++)
        {
            double t = (double)x / (width - 1);
            // Halfway between a linear fade and the full cubic taper.
            double alpha = 255 * (1 - t) * (1 - 0.5 * t * t * t);
            // Preserve the slope at 80% and reach the surface with zero slope.
            if (t > 0.8)
            {
                double tail = (t - 0.8) / 0.2;
                alpha *= 1 - tail * tail;
                double weight = tail * tail * (3 - 2 * tail);
                alpha -= weight * (alpha - LimitBrightness(alpha, status, surface));
            }

            double blend = alpha / 255;
            double strength = Math.Min(5, Math.Min(alpha, 255 - alpha)) / 255;
            for (int y = 0; y < height; y++)
            {
                int offset = (y * width + x) * 4;
                pixels[offset] = Dither(surface.B, status.B);
                pixels[offset + 1] = Dither(surface.G, status.G);
                pixels[offset + 2] = Dither(surface.R, status.R);
                pixels[offset + 3] = 255;
            }

            byte Dither(byte background, byte foreground)
            {
                int delta = foreground - background;
                double channel = background + delta * blend;
                // Preserve the previous noise range in each channel. Stochastic rounding
                // keeps sub-level differences visible as progressively sparser pixels.
                double noise = (2 * random.NextDouble() - 1) * Math.Abs(delta) * strength;
                return (byte)Math.Floor(channel + noise + random.NextDouble());
            }
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32,
            null, pixels, width * 4);
        var gradient = new ImageBrush(bitmap);
        gradient.Freeze();
        return gradient;
    }

    // Keep the blended tail within the brightness of a moderate neutral fade.
    // Compare in linear light after blending the actual sRGB channel values.
    private static double LimitBrightness(double alpha, Color status, Color surface)
    {
        static double Linear(double channel)
        {
            double s = channel / 255;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        double Luminance(double a) =>
            0.2126 * Linear(surface.R + (status.R - surface.R) * a / 255) +
            0.7152 * Linear(surface.G + (status.G - surface.G) * a / 255) +
            0.0722 * Linear(surface.B + (status.B - surface.B) * a / 255);

        // Allow a rise of 110 sRGB levels at full opacity, scaled by the remaining alpha.
        double rise = 110 * alpha / 255;
        double limit = 0.2126 * Linear(surface.R + rise) +
                       0.7152 * Linear(surface.G + rise) +
                       0.0722 * Linear(surface.B + rise);
        if (Luminance(alpha) <= limit)
            return alpha;

        double low = 0, high = alpha;
        while (high - low > 0.01)
        {
            double mid = (low + high) / 2;
            if (Luminance(mid) > limit)
                high = mid;
            else
                low = mid;
        }
        return low;
    }
}
