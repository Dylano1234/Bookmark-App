using Bookmark_App.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for ListView.xaml
    /// </summary>
    public partial class ListView : UserControl
    {
        public ListView()
        {
            InitializeComponent();
            this.DataContextChanged += ListView_DataContextChanged;
        }

        private void ListView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            // Hook into the ViewModel to provide scroll-to-top functionality
            if (DataContext is ListViewModel viewModel)
            {
                viewModel.ScrollToTopRequested += ScrollToTop;
            }
        }

        /// <summary>
        /// Scrolls the content area to the top
        /// </summary>
        public void ScrollToTop()
        {
            ContentScrollViewer.ScrollToHome();
        }
    }
}
