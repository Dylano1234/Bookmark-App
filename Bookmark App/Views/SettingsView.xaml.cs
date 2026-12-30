using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Bookmark_App.Views;

public partial class SettingsView : UserControl
{
    private void SettingsTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { TemplatedParent: TabItem tab }) return;

        tab.IsSelected = true;
        if (InputManager.Current.MostRecentInputDevice is KeyboardDevice && tab.Content is ScrollViewer page)
        {
            SettingsTabs.UpdateLayout();
            page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    public SettingsView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                SettingsTabs.SelectedIndex = 0;
                ThemeSelector.Focus();
            }
        };
    }
}
