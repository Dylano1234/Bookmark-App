using System.Windows.Controls;

namespace Bookmark_App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
                ThemeSelector.Focus();
        };
    }
}
