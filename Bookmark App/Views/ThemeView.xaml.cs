using Bookmark_App.Models;
using Bookmark_App.Services;
using Bookmark_App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bookmark_App.Views
{
    public partial class ThemeView : UserControl
    {
        private ThemeViewModel? _viewModel;

        public ThemeView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_viewModel is not null)
                _viewModel.EditorColorsChanged -= OnEditorColorsChanged;

            _viewModel = DataContext as ThemeViewModel;
            if (_viewModel is not null)
            {
                _viewModel.EditorColorsChanged += OnEditorColorsChanged;
                PaintMockup();
            }
        }

        private void OnEditorColorsChanged(object? sender, EventArgs e) => PaintMockup();

        /// <summary>
        /// The mockup's own Theme.* brushes shadow the application's, so it shows the
        /// editor's colors while the rest of the app keeps the applied theme.
        /// </summary>
        private void PaintMockup()
        {
            if (_viewModel is not null)
                ThemeService.WriteBrushes(MockupRoot.Resources, _viewModel.GetEditorColors());
        }

        private void MockupRoot_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel is null)
                return;

            for (var element = e.OriginalSource as DependencyObject; element is not null && element != MockupRoot; element = GetParent(element))
            {
                if (element is FrameworkElement { Tag: string tag } && Enum.TryParse<ThemeColor>(tag, out var group))
                {
                    _viewModel.SelectColor(group);
                    e.Handled = true;
                    return;
                }
            }
        }

        private static DependencyObject? GetParent(DependencyObject element) =>
            element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);

        private void ThemeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Keep the selected theme visible, e.g. a newly created one at the bottom of a long list.
            if (ThemeList.SelectedItem is { } item)
                ThemeList.ScrollIntoView(item);
        }

        private void NamePopup_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true)
            {
                // Let the popup render first, then put the caret in the name box with the text selected.
                Dispatcher.BeginInvoke(() =>
                {
                    PendingNameBox.Focus();
                    PendingNameBox.SelectAll();
                }, System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        private void ColorRow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel is not null && sender is FrameworkElement { DataContext: ThemeColorEntry entry })
            {
                _viewModel.ActiveColor = entry;
            }
        }
    }
}
