using Bookmark_App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Bookmark_App.Views;

public partial class MainWindow
{
    private readonly Dictionary<FrameworkElement, UIElement?> _returnFocus = new();
    private FrameworkElement[] _screens = [];

    private FrameworkElement? ActiveScreen => _screens.FirstOrDefault(screen => screen.IsVisible);
    private FrameworkElement ActiveFocusScope => MessageOverlay.IsVisible ? MessageOverlay : ActiveScreen ?? AppContent;

    private void InitializeEditorNavigation()
    {
        _screens = [SyncChoiceScreen, ShortcutScreen, ListItemDetailScreen.Scraper, ListItemDetailScreen, ListCreationScreen, SettingsScreen];
        // A background click can leave focus inside the current navigation scope
        // without adding the scope itself to the Tab order.
        foreach (var scope in _screens.Append(AppContent).Append(MessageOverlay))
        {
            scope.Focusable = true;
            KeyboardNavigation.SetIsTabStop(scope, false);
            scope.FocusVisualStyle = null;
        }

        foreach (var screen in _screens)
        {
            KeyboardNavigation.SetTabNavigation(screen, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetControlTabNavigation(screen, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(screen, KeyboardNavigationMode.Contained);
            screen.IsVisibleChanged += ScreenVisibilityChanged;
        }
    }

    private void DismissBackgroundFocus()
    {
        var scope = ActiveFocusScope;
        if (Keyboard.FocusedElement is not UIElement focused || !scope.IsAncestorOf(focused) ||
            focused.IsMouseOver || focused.IsMouseCaptureWithin)
            return;

        // Let the clicked control handle focus first, including clicks on a
        // text selection, a dropdown item or a button that opens another screen.
        Dispatcher.InvokeAsync(() =>
        {
            if (scope == ActiveFocusScope && scope.IsVisible && scope.IsEnabled && Keyboard.FocusedElement == focused)
                scope.Focus();
        }, DispatcherPriority.Input);
    }

    private void ScreenVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        var screen = (FrameworkElement)sender;
        UIElement? restore = null;
        if (screen.IsVisible)
            _returnFocus[screen] = Keyboard.FocusedElement as UIElement;
        else
            _returnFocus.Remove(screen, out restore);

        Dispatcher.InvokeAsync(() =>
        {
            if (_messageResult != null || !IsVisible) return;
            var top = ActiveScreen;
            if (restore is { IsVisible: true, IsEnabled: true } &&
                (top == null || top.IsAncestorOf(restore)) && restore.Focus()) return;
            if (top == null || top.IsKeyboardFocusWithin) return;
            if (top == ListItemDetailScreen) ListItemDetailScreen.ItemTitleInput.Focus();
            else if (top == ListCreationScreen) ListCreationScreen.ListTitleInput.Focus();
            else if (top == ListItemDetailScreen.Scraper) ListItemDetailScreen.Scraper.ScrapingUrlInput.Focus();
            else top.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }, DispatcherPriority.Loaded);
    }

    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnPreviewGotKeyboardFocus(e);
        if (_messageResult == null && ActiveScreen is { } top && e.NewFocus is UIElement target &&
            AppContent.IsAncestorOf(target) && !top.IsAncestorOf(target) && target != top)
            e.Handled = true;
    }

    private bool FocusInvalidField()
    {
        var top = ActiveScreen;
        var scraper = ListItemDetailScreen.Scraper;
        if (top == scraper)
            return Uri.TryCreate(scraper.ScrapingUrlInput.Text, UriKind.Absolute, out _)
                ? scraper.ConfigInput.Focus() : scraper.ScrapingUrlInput.Focus();
        if (top == ListCreationScreen) return ListCreationScreen.ListTitleInput.Focus();
        return top == ListItemDetailScreen && ListItemDetailScreen.FirstInvalidField().Focus();
    }

    private bool HandleEditorShortcut(Key key, bool repeat)
    {
        if (_messageResult != null || _closing || DataContext is not MainViewModel vm) return false;
        var modifiers = Keyboard.Modifiers;
        if (ActiveScreen is { } screen)
        {
            if (modifiers != ModifierKeys.Control || key != Key.S) return false;
            if (!repeat && screen == ListCreationScreen) vm.CreateListViewModel.SaveListCommand.Execute(null);
            if (!repeat && screen == ListItemDetailScreen) vm.ListItemDetailViewModel.SaveListItemCommand.Execute(null);
            return true;
        }

        if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.N)
        {
            if (!repeat) vm.OpenCreateListCommand.Execute(null);
            return true;
        }
        if (modifiers == ModifierKeys.Control && key == Key.OemComma)
        {
            if (!repeat) vm.OpenSettingsViewCommand.Execute(null);
            return true;
        }
        if (vm.CurrentViewModel is not ListViewModel list) return false;
        switch (modifiers, key)
        {
            case (ModifierKeys.Control, Key.F): list.FocusSearch(); break;
            case (ModifierKeys.Control, Key.N):
                if (!repeat) vm.OpenListItemDetailViewNewCommand.Execute(null);
                break;
            case (ModifierKeys.None, Key.F2):
                if (!repeat) vm.OpenEditListCommand.Execute(list.CurrentList);
                break;
            default: return false;
        }
        return true;
    }
}
