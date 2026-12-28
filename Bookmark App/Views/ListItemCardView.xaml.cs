using System.Windows;
using System.Windows.Controls;
using Bookmark_App.Converters;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for ListItemCardView.xaml
    /// </summary>
    public partial class ListItemCardView : UserControl
    {
        public ListItemCardView()
        {
            InitializeComponent();
        }

        private void ListItemCardView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var margin = CardSurface.Margin;
            var screenScale = ScreenHeightScaleConverter.GetScale(this);
            if (e.NewSize.Width <= 0 || screenScale <= 0)
            {
                return;
            }

            var availableSurfaceWidth = e.NewSize.Width - margin.Left - margin.Right;
            var minimumSurfaceWidth = 900 * screenScale;
            StatusGradient.Width = minimumSurfaceWidth / 2;
            var targetWidth = Math.Max(minimumSurfaceWidth, availableSurfaceWidth);
            if (double.IsNaN(CardSurface.Width) || Math.Abs(CardSurface.Width - targetWidth) > 0.1)
            {
                CardSurface.Width = targetWidth;
            }

            var desiredGap = Math.Max(0, 135 * screenScale - ProgressColumn.ActualWidth);
            if (Math.Abs(ProgressColumnGap.Width.Value - desiredGap) > 0.1)
            {
                ProgressColumnGap.Width = new GridLength(desiredGap);
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
