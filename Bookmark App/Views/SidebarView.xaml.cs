using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Bookmark_App.Views;

public partial class SidebarView : UserControl
{
    public static readonly DependencyProperty ExpansionProperty = DependencyProperty.Register(
        nameof(Expansion), typeof(double), typeof(SidebarView),
        new PropertyMetadata(1d, (sender, args) => ((SidebarView)sender).ApplyExpansion((double)args.NewValue)));

    public double Expansion => (double)GetValue(ExpansionProperty);

    private void ApplyExpansion(double progress)
    {
        SidebarPanel.Width = 26 + 74 * progress;
        ChevronRotation.Angle = 180 * (1 - progress);
        // Hide the bookmark before the moving chevrons reach it.
        Bookmark.Opacity = Math.Clamp((progress - 0.4) / 0.6, 0, 1);
    }

    private void CollapseChanged(object sender, RoutedEventArgs e)
    {
        var from = Expansion;
        var to = CollapseButton.IsChecked == true ? 0d : 1d;
        SetValue(ExpansionProperty, to);
        if (!IsVisible || !SystemParameters.ClientAreaAnimation || from == to)
        {
            BeginAnimation(ExpansionProperty, null);
            return;
        }

        var duration = TimeSpan.FromMilliseconds(200 * Math.Abs(to - from));
        BeginAnimation(ExpansionProperty, new DoubleAnimation(from, to, duration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
            FillBehavior = FillBehavior.Stop
        });
    }

    private void ListMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not Button { DataContext: Models.List list, ContextMenu: { } menu } ||
            DataContext is not ViewModels.MainViewModel main) return;
        menu.Items.Clear();
        menu.Items.Add(MenuActions.Entry("Edit list", () => main.OpenEditListCommand.Execute(list)));
        menu.Items.Add(MenuActions.Delete("Delete list", () => main.DeleteSidebarListAsync(list)));
    }

    private readonly DispatcherTimer _hoverTimer = new();

    public SidebarView()
    {
        InitializeComponent();
        CollapseButton.Loaded += InitializeCollapseState;
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            SyncCard.Visibility = SyncStatus.IsMouseOver && SyncStatus.IsVisible && SyncStatus.IsEnabled
                ? Visibility.Visible
                : Visibility.Collapsed;
        };
    }

    private void InitializeCollapseState(object sender, RoutedEventArgs e)
    {
        CollapseButton.Loaded -= InitializeCollapseState;
        SetValue(ExpansionProperty, CollapseButton.IsChecked == true ? 0d : 1d);
        CollapseButton.Checked += CollapseChanged;
        CollapseButton.Unchecked += CollapseChanged;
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
