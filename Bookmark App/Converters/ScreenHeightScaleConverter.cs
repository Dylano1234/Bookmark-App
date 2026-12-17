using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Bookmark_App.Converters
{
    public sealed class ScreenHeightScaleConverter : IValueConverter
    {
        public static double GetScale(Visual visual)
        {
            return Math.Max(0, SystemParameters.WorkArea.Height - SystemParameters.WindowCaptionHeight) / 1009.0;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var parameterText = parameter?.ToString();
            var scale = value is Visual visual
                ? GetScale(visual)
                : Math.Max(0, SystemParameters.WorkArea.Height - SystemParameters.WindowCaptionHeight) / 1009.0;

            if (targetType == typeof(Thickness) && parameterText?.Contains(',') == true)
            {
                var values = parameterText.Split(',');
                if (values.Length != 4 ||
                    !double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var left) ||
                    !double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var top) ||
                    !double.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var right) ||
                    !double.TryParse(values[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var bottom))
                {
                    return DependencyProperty.UnsetValue;
                }

                return new Thickness(left * scale, top * scale, right * scale, bottom * scale);
            }

            if (!double.TryParse(parameterText, NumberStyles.Float, CultureInfo.InvariantCulture, out var baseValue))
            {
                return DependencyProperty.UnsetValue;
            }

            return targetType == typeof(Thickness)
                ? new Thickness(baseValue * scale)
                : baseValue * scale;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
