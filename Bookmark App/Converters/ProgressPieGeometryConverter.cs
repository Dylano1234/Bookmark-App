using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Bookmark_App.Converters
{
    public sealed class ProgressPieGeometryConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not double progress || double.IsNaN(progress) || progress <= 0)
            {
                return Geometry.Empty;
            }

            progress = Math.Min(progress, 1);
            if (progress >= 1)
            {
                return new EllipseGeometry(new Point(4, 4), 4, 4);
            }

            var angle = progress * 2 * Math.PI;
            var endpoint = new Point(
                4 + 4 * Math.Sin(angle),
                4 - 4 * Math.Cos(angle));
            var figure = new PathFigure
            {
                StartPoint = new Point(4, 4),
                IsClosed = true
            };
            figure.Segments.Add(new LineSegment(new Point(4, 0), true));
            figure.Segments.Add(new ArcSegment(
                endpoint,
                new Size(4, 4),
                0,
                progress > 0.5,
                SweepDirection.Clockwise,
                true));

            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
