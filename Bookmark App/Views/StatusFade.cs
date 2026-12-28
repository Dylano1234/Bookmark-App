using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bookmark_App.Views;

internal static class StatusFade
{
    // One static alpha texture for all cards. The status and surface brushes stay themeable.
    public static ImageBrush Mask { get; } = CreateMask();

    private static ImageBrush CreateMask()
    {
        const int width = 640, height = 160;
        var pixels = new byte[width * height * 4];
        var random = new Random(42);

        for (int x = 0; x < width; x++)
        {
            double t = (double)x / (width - 1);
            // Start linearly, then ease into the surface with zero slope at the end.
            double alpha = 255 * (1 - t) * (1 - t * t * t);
            double amplitude = Math.Min(3, Math.Min(alpha, 255 - alpha));
            for (int y = 0; y < height; y++)
            {
                double noise = (2 * random.NextDouble() - 1) * amplitude;
                pixels[(y * width + x) * 4 + 3] = (byte)Math.Round(alpha + noise);
            }
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32,
            null, pixels, width * 4);
        var mask = new ImageBrush(bitmap);
        mask.Freeze();
        return mask;
    }
}
