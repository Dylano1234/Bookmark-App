using Bookmark_App.Converters;
using System.Globalization;
using System.Windows;

namespace Bookmark_App.Tests;

public class RequiredMarkerTests
{
    [Theory]
    [InlineData(null, Visibility.Visible)]
    [InlineData("", Visibility.Visible)]
    [InlineData("  \t ", Visibility.Visible)]
    [InlineData("0.0", Visibility.Hidden)]
    [InlineData("1.0", Visibility.Hidden)]
    [InlineData("Example", Visibility.Hidden)]
    public void ReservesSpaceForPopulatedFields(string? text, Visibility expected)
    {
        var converter = new RequiredMarkerVisibilityConverter();
        Assert.Equal(expected, converter.Convert(text!, typeof(Visibility), null!, CultureInfo.InvariantCulture));
    }
}
