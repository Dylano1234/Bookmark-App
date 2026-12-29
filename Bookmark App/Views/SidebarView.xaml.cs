using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Bookmark_App.Views;

public partial class SidebarView : UserControl
{
    private readonly DispatcherTimer _hoverTimer = new();

    public SidebarView()
    {
        InitializeComponent();
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            SyncCard.Visibility = SyncStatus.IsMouseOver && SyncStatus.IsVisible && SyncStatus.IsEnabled
                ? Visibility.Visible
                : Visibility.Collapsed;
        };
    }

    private void SyncStatus_MouseEnter(object sender, MouseEventArgs e)
    {
        _hoverTimer.Stop();
        if (SyncCard.Visibility != Visibility.Visible)
        {
            _hoverTimer.Interval = TimeSpan.FromMilliseconds(350);
            _hoverTimer.Start();
        }
    }

    private void SyncStatus_MouseLeave(object sender, MouseEventArgs e)
    {
        _hoverTimer.Stop();
        if (SyncCard.Visibility == Visibility.Visible)
        {
            // Allow diagonal movement from the narrow sidebar onto the wider card.
            _hoverTimer.Interval = TimeSpan.FromMilliseconds(250);
            _hoverTimer.Start();
        }
    }

    private void SyncStatus_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!SyncStatus.IsVisible)
            HideSyncCard();
    }

    private void SyncStatus_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && SyncCard.IsVisible)
        {
            HideSyncCard();
            e.Handled = true;
        }
    }

    private void UploadNow_Click(object sender, RoutedEventArgs e) => HideSyncCard();

    private void HideSyncCard()
    {
        _hoverTimer.Stop();
        SyncCard.Visibility = Visibility.Collapsed;
    }
}
