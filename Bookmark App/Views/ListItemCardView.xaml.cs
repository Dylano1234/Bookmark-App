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
            var logicalHeight = CardSurface.Height + margin.Top + margin.Bottom;
            if (e.NewSize.Height <= 0 || logicalHeight <= 0)
            {
                return;
            }

            var scale = e.NewSize.Height / logicalHeight;
            var widthAtCurrentScale = e.NewSize.Width / scale - margin.Left - margin.Right;
            CardSurface.Width = Math.Max(900, widthAtCurrentScale);
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
