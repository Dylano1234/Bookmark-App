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
        private void ItemMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (DataContext is not Models.ListItem item ||
                Window.GetWindow(this)?.DataContext is not ViewModels.MainViewModel { CurrentViewModel: ViewModels.ListViewModel page } main)
                return;

            var entries = ContextMenu.Items;
            entries.Clear();
            entries.Add(MenuActions.Entry("Edit item", () => main.OpenListItemDetailViewCommand.Execute(item)));
            var url = item.url?.Trim();
            var open = MenuActions.Entry("Open link", () => main.OpenUrlCommand.Execute(url));
            open.IsEnabled = Uri.TryCreate(url, UriKind.Absolute, out var link) &&
                (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp);
            entries.Add(open);
            var copy = MenuActions.Entry("Copy link", () => Clipboard.SetText(url!));
            copy.IsEnabled = !string.IsNullOrEmpty(url);
            entries.Add(copy);

            var statuses = MenuActions.Entry("Change status");
            foreach (var status in Enum.GetValues<Models.ItemStatus>())
            {
                if (status == Models.ItemStatus.All) continue;
                var choice = MenuActions.Entry(page.Labels.Status(status), () => page.ChangeStatus(item, status));
                choice.IsChecked = item.status == status;
                statuses.Items.Add(choice);
            }
            entries.Add(statuses);
            entries.Add(MenuActions.Delete("Delete item", async () =>
            {
                if (await main.DeleteItemAsync(page.CurrentList.id, item, item.title))
                    page.RefreshItems();
            }));
        }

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
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
