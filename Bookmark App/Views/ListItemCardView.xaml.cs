using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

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
            var screenScale = SystemParameters.PrimaryScreenHeight / 1080.0;
            if (e.NewSize.Width <= 0 || screenScale <= 0)
            {
                return;
            }

            var widthAtScreenScale = e.NewSize.Width / screenScale - margin.Left - margin.Right;
            var targetWidth = Math.Max(900, widthAtScreenScale);
            if (double.IsNaN(CardSurface.Width) || Math.Abs(CardSurface.Width - targetWidth) > 0.1)
            {
                CardSurface.Width = targetWidth;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
