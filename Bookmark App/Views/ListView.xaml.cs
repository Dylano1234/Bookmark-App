using Bookmark_App.Converters;
using Bookmark_App.ViewModels;
using System;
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

        private void StatusButtonsContainer_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateStatusButtonsSize(StatusButtonsContainer.ActualWidth);
        }

        private void StatusButtonsContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateStatusButtonsSize(e.NewSize.Width);
        }

        private void UpdateStatusButtonsSize(double availableWidth)
        {
            var screenScale = ScreenHeightScaleConverter.GetScale(this);
            if (availableWidth <= 0 || screenScale <= 0)
            {
                return;
            }

            var minimumWidth = 780 * screenScale;
            var targetWidth = Math.Max(minimumWidth, availableWidth);
            if (Math.Abs(StatusButtonsGrid.Width - targetWidth) > 0.1)
            {
                StatusButtonsGrid.Width = targetWidth;
            }

            var targetHeight = 40 * screenScale * Math.Min(1, availableWidth / targetWidth);
            if (Math.Abs(StatusButtonsRow.MinHeight - targetHeight) > 0.1)
            {
                StatusButtonsRow.MinHeight = targetHeight;
                StatusButtonsRow.MaxHeight = targetHeight;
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
