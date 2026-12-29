using Bookmark_App.Converters;
using Bookmark_App.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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
            if (e.OldValue is ListViewModel old)
            {
                old.ScrollToTopRequested -= ScrollToTop;
                old.SearchRequested -= FocusSearch;
            }
            if (DataContext is ListViewModel viewModel)
            {
                viewModel.ScrollToTopRequested += ScrollToTop;
                viewModel.SearchRequested += FocusSearch;
            }
        }

        private void FocusSearch()
        {
            FilterTextBox.Focus();
            FilterTextBox.SelectAll();
        }

        private void ClearSearch_Click(object sender, RoutedEventArgs e)
        {
            FilterTextBox.Clear();
            FocusSearch();
        }

        private void Search_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || FilterTextBox.Text.Length == 0) return;
            e.Handled = true;
            FilterTextBox.Clear();
        }

        private void Page_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            if (e.Key == Key.Enter && int.TryParse(PageInput.Text, out int page) && DataContext is ListViewModel list)
                list.GoToPage(page);
            PageInput.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
            PageInput.SelectAll();
        }

        private void Page_LostFocus(object sender, KeyboardFocusChangedEventArgs e) =>
            PageInput.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();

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
