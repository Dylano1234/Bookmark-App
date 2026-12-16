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
            CardSurface.Width = Math.Max(900, e.NewSize.Width - CardScaleViewbox.Margin.Left - CardScaleViewbox.Margin.Right);
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
