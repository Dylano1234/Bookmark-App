using System;
using System.Windows;
using System.Windows.Controls;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for HomeView.xaml
    /// </summary>
    public partial class HomeView : UserControl
    {
        public static readonly DependencyProperty HomeCardWidthProperty =
            DependencyProperty.Register(nameof(HomeCardWidth), typeof(double), typeof(HomeView), new PropertyMetadata(390.0));

        public static readonly DependencyProperty HomeCardHeightProperty =
            DependencyProperty.Register(nameof(HomeCardHeight), typeof(double), typeof(HomeView), new PropertyMetadata(270.0));

        public double HomeCardWidth
        {
            get => (double)GetValue(HomeCardWidthProperty);
            private set => SetValue(HomeCardWidthProperty, value);
        }

        public double HomeCardHeight
        {
            get => (double)GetValue(HomeCardHeightProperty);
            private set => SetValue(HomeCardHeightProperty, value);
        }

        public HomeView()
        {
            InitializeComponent();
            Loaded += HomeView_Loaded;
        }

        private void HomeView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateCardDimensions();
        }

        private void ListsScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateCardDimensions();
        }

        private void ListsScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            UpdateCardDimensions();
        }

        private void UpdateCardDimensions()
        {
            var screenScale = SystemParameters.PrimaryScreenHeight / 1080.0;
            var baseWidth = 390 * screenScale;
            var baseHeight = 270 * screenScale;
            var availableWidth = ListsScrollViewer.ViewportWidth;

            if (double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 0)
            {
                availableWidth = ListsScrollViewer.ActualWidth;
            }

            if (availableWidth <= 0)
            {
                return;
            }

            var widthScale = Math.Min(1, availableWidth / (2.05 * baseWidth));
            HomeCardWidth = baseWidth * widthScale;
            HomeCardHeight = baseHeight * widthScale;
        }
    }
}
