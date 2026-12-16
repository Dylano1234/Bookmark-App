using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Bookmark_App.Converters
{
    public sealed class ScreenHeightScaleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (!double.TryParse(parameter?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var baseValue))
            {
                return DependencyProperty.UnsetValue;
            }

            return baseValue * (SystemParameters.PrimaryScreenHeight / 1080.0);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
