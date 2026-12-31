using Bookmark_App.DataAccess;
using Bookmark_App.Services;
using Bookmark_App.Views;
using System.Configuration;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Bookmark_App
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private void ComboBoxPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not ComboBox { IsEditable: false } combo ||
                e.Key is not (Key.Space or Key.Enter) || Keyboard.Modifiers != ModifierKeys.None)
                return;

            if (!combo.IsDropDownOpen)
            {
                if (!combo.IsKeyboardFocused) return;
                e.Handled = true;
                if (!e.IsRepeat)
                    combo.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);
                return;
            }

            // Tab can move keyboard focus without moving WPF's internal highlight.
            if (Keyboard.FocusedElement is not ComboBoxItem row) return;
            var index = combo.ItemContainerGenerator.IndexFromContainer(row);
            if (index < 0) return;

            e.Handled = true;
            if (e.IsRepeat) return;
            combo.SetCurrentValue(ComboBox.SelectedIndexProperty, index);
            combo.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false);
        }

        private void ComboPopupOpened(object sender, EventArgs e)
        {
            if (sender is not ComboPopup { TemplatedParent: ComboBox combo, Child: Decorator { Child: Border menu } } popup ||
                combo.Template.FindName("ComboSurface", combo) is not Border field ||
                PresentationSource.FromVisual(menu)?.RootVisual is not Visual popupRoot)
                return;

            // WPF can place the popup above the field near the bottom of the screen.
            var above = popupRoot.PointToScreen(default).Y < field.PointToScreen(default).Y;
            var top = new CornerRadius(5, 5, 0, 0);
            var bottom = new CornerRadius(0, 0, 5, 5);
            menu.CornerRadius = above ? top : bottom;
            popup.SlideIn(menu, field, above);
        }

        private void ComboPopupClosed(object sender, EventArgs e)
        {
            if (sender is Popup { TemplatedParent: ComboBox combo } &&
                combo.Template?.FindName("ComboSurface", combo) is Border field)
            {
                field.ClearValue(Border.CornerRadiusProperty);
                ButtonInteractionBehavior.RefreshComboHover(combo);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Initialize DB
            SQLitePCL.Batteries.Init();
            DatabaseInitializer.Initialize();
            ScrapingConfigInitializer.Initialize();
            ThemeService.Initialize();

            // Start main window
            var mainWindow = new MainWindow();
            mainWindow.Show();
        }
    }

}
