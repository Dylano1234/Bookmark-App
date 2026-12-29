using System.Globalization;
using System.Windows.Data;

namespace Bookmark_App.Converters;

// The sidebar's Viewbox applies this ratio automatically. Use the same
// dimensions for actions outside it, independent of the header's row height.
public sealed class ActionButtonSizeConverter : IValueConverter
{
    public const double SidebarHeight = 265.5263;
    public const double ActionDiameter = 15;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double height ? height * ActionDiameter / SidebarHeight : 0d;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
