using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bookmark_App.Converters
{
    public sealed class ByteArrayToImageSourceConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is null)
            {
                return null;
            }

            if (value == DependencyProperty.UnsetValue || value == Binding.DoNothing)
            {
                return value;
            }

            if (value is not byte[] imageBytes)
            {
                throw new InvalidOperationException($"Expected image bytes, but received {value.GetType().FullName}.");
            }

            if (imageBytes.Length == 0)
            {
                return null;
            }

            using var stream = new MemoryStream(imageBytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (parameter is string size && int.TryParse(size, out int width) && width > 0)
                bitmap.DecodePixelWidth = width;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
