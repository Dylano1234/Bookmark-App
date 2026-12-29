using Bookmark_App.ViewModels;
using System.Globalization;
using System.Windows.Data;

namespace Bookmark_App.Converters;

public sealed class ActiveDestinationConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values switch
        {
            [HomeViewModel, null] => true,
            [ListViewModel page, Models.List list] => page.CurrentList.id == list.id,
            _ => false
        };

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
