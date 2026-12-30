using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Bookmark_App;

public static class ButtonInteractionBehavior
{
    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State",
        typeof(ControlState),
        typeof(ButtonInteractionBehavior));

    private static readonly DependencyProperty IconStateProperty = DependencyProperty.RegisterAttached(
        "IconState",
        typeof(IconState),
        typeof(ButtonInteractionBehavior));

    private static readonly DependencyPropertyDescriptor? BackgroundDescriptor =
        DependencyPropertyDescriptor.FromProperty(Control.BackgroundProperty, typeof(Control));

    private static readonly DependencyPropertyDescriptor? IsPressedDescriptor =
        DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase));

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(ButtonInteractionBehavior),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static readonly DependencyProperty IsDestructiveProperty = DependencyProperty.RegisterAttached(
        "IsDestructive",
        typeof(bool),
        typeof(ButtonInteractionBehavior),
        new PropertyMetadata(false));

    public static bool GetIsDestructive(DependencyObject element) => (bool)element.GetValue(IsDestructiveProperty);

    public static void SetIsDestructive(DependencyObject element, bool value) => element.SetValue(IsDestructiveProperty, value);

    public static readonly DependencyProperty IsIconInteractionEnabledProperty = DependencyProperty.RegisterAttached(
        "IsIconInteractionEnabled",
        typeof(bool),
        typeof(ButtonInteractionBehavior),
        new PropertyMetadata(false, OnIsIconInteractionEnabledChanged));

    public static bool GetIsIconInteractionEnabled(DependencyObject element) => (bool)element.GetValue(IsIconInteractionEnabledProperty);

    public static void SetIsIconInteractionEnabled(DependencyObject element, bool value) => element.SetValue(IsIconInteractionEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not Control control || control is not (ButtonBase or TextBox or ComboBox or ComboBoxItem))
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var state = new ControlState(control.Background);
            control.SetValue(StateProperty, state);
            control.Loaded += OnLoaded;
            control.MouseEnter += OnMouseStateChanged;
            control.MouseLeave += OnMouseStateChanged;
            control.IsEnabledChanged += OnInteractionStateChanged;
            if (control is ComboBoxItem)
                control.Unloaded += OnItemUnloaded;
            else
                BackgroundDescriptor?.AddValueChanged(control, OnBackgroundChanged);
            if (control is ButtonBase)
                IsPressedDescriptor?.AddValueChanged(control, OnMouseStateChanged);
            else
            {
                control.PreviewMouseLeftButtonDown += OnMouseStateChanged;
                control.PreviewMouseLeftButtonUp += OnMouseStateChanged;
                control.LostMouseCapture += OnMouseStateChanged;
                if (control is TextBox)
                    control.IsKeyboardFocusWithinChanged += OnInteractionStateChanged;
                if (control is ComboBox combo)
                {
                    combo.DropDownOpened += OnMouseStateChanged;
                    combo.DropDownClosed += OnMouseStateChanged;
                }
            }

            if (control.IsLoaded)
            {
                state.BaseBrush = control.Background;
            }
        }
        else if (control.GetValue(StateProperty) is ControlState state)
        {
            control.Loaded -= OnLoaded;
            control.MouseEnter -= OnMouseStateChanged;
            control.MouseLeave -= OnMouseStateChanged;
            control.IsEnabledChanged -= OnInteractionStateChanged;
            if (control is ComboBoxItem)
                control.Unloaded -= OnItemUnloaded;
            else
                BackgroundDescriptor?.RemoveValueChanged(control, OnBackgroundChanged);
            if (control is ButtonBase)
                IsPressedDescriptor?.RemoveValueChanged(control, OnMouseStateChanged);
            else
            {
                control.PreviewMouseLeftButtonDown -= OnMouseStateChanged;
                control.PreviewMouseLeftButtonUp -= OnMouseStateChanged;
                control.LostMouseCapture -= OnMouseStateChanged;
                if (control is TextBox)
                    control.IsKeyboardFocusWithinChanged -= OnInteractionStateChanged;
                if (control is ComboBox combo)
                {
                    combo.DropDownOpened -= OnMouseStateChanged;
                    combo.DropDownClosed -= OnMouseStateChanged;
                }
            }
            if (state.IsAdjusted)
                control.InvalidateProperty(Control.BackgroundProperty);
            control.ClearValue(StateProperty);
        }
    }

    private static void OnIsIconInteractionEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not ButtonBase button)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var state = new IconState();
            button.SetValue(IconStateProperty, state);
            button.Loaded += OnIconButtonLoaded;
            button.MouseEnter += OnIconButtonStateChanged;
            button.MouseLeave += OnIconButtonStateChanged;
            button.IsEnabledChanged += OnIconButtonEnabledChanged;
            IsPressedDescriptor?.AddValueChanged(button, OnIconButtonStateChanged);
            if (button.IsLoaded)
            {
                CaptureIcon(button, state);
            }
        }
        else if (button.GetValue(IconStateProperty) is IconState state)
        {
            button.Loaded -= OnIconButtonLoaded;
            button.MouseEnter -= OnIconButtonStateChanged;
            button.MouseLeave -= OnIconButtonStateChanged;
            button.IsEnabledChanged -= OnIconButtonEnabledChanged;
            IsPressedDescriptor?.RemoveValueChanged(button, OnIconButtonStateChanged);
            SetIconStroke(state, state.BaseStroke);
            button.ClearValue(IconStateProperty);
        }
    }

    private static void OnIconButtonLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ButtonBase button && button.GetValue(IconStateProperty) is IconState state)
        {
            CaptureIcon(button, state);
        }
    }

    private static void CaptureIcon(ButtonBase button, IconState state)
    {
        state.Icon = button.Content as Path;
        state.BaseStroke = state.Icon?.Stroke;
        ApplyIconStroke(button, state);
    }

    private static void OnIconButtonStateChanged(object? sender, EventArgs e)
    {
        if (sender is ButtonBase button && button.GetValue(IconStateProperty) is IconState state)
        {
            ApplyIconStroke(button, state);
        }
    }

    private static void OnIconButtonEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is ButtonBase button && button.GetValue(IconStateProperty) is IconState state)
        {
            ApplyIconStroke(button, state);
        }
    }

    private static void ApplyIconStroke(ButtonBase button, IconState state)
    {
        if (state.Icon is null || state.BaseStroke is null)
        {
            return;
        }

        if (!button.IsEnabled || (!button.IsMouseOver && !button.IsPressed))
        {
            if (state.IsAdjusted)
            {
                SetIconStroke(state, state.BaseStroke);
                state.IsAdjusted = false;
            }
            return;
        }

        // Re-read the resting stroke so a theme change since the last hover is picked up.
        if (!state.IsAdjusted && state.Icon.Stroke is not null)
        {
            state.BaseStroke = state.Icon.Stroke;
        }

        state.IsAdjusted = true;
        var adjustment = button.IsPressed ? -0.12 : 0.3;
        var adjustedStroke = AdjustBrush(state.BaseStroke, adjustment, button.IsPressed);
        if (adjustedStroke is not null)
        {
            SetIconStroke(state, adjustedStroke);
        }
    }

    private static void SetIconStroke(IconState state, Brush? stroke)
    {
        state.IsApplying = true;
        try
        {
            state.Icon?.SetCurrentValue(Shape.StrokeProperty, stroke);
        }
        finally
        {
            state.IsApplying = false;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Control control && control.GetValue(StateProperty) is ControlState state)
        {
            state.BaseBrush = control.Background;
            ApplyInteractionBackground(control, state);
        }
    }

    // A popup can close before its pressed row receives MouseLeave.
    private static void OnItemUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBoxItem item && item.GetValue(StateProperty) is ControlState { IsAdjusted: true } state)
        {
            state.IsAdjusted = false;
            item.InvalidateProperty(Control.BackgroundProperty);
        }
    }

    internal static void RefreshComboHover(ComboBox combo) => OnMouseStateChanged(combo, EventArgs.Empty);

    private static void OnMouseStateChanged(object? sender, EventArgs e)
    {
        if (sender is Control control && control.GetValue(StateProperty) is ControlState state)
        {
            ApplyInteractionBackground(control, state);
        }
    }

    private static void OnInteractionStateChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is Control control && control.GetValue(StateProperty) is ControlState state)
        {
            ApplyInteractionBackground(control, state);
        }
    }

    private static void OnBackgroundChanged(object? sender, EventArgs e)
    {
        if (sender is not Control control ||
            control.GetValue(StateProperty) is not ControlState state ||
            state.IsApplying)
        {
            return;
        }

        control.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (!ReferenceEquals(control.GetValue(StateProperty), state) || state.IsApplying)
            {
                return;
            }

            state.BaseBrush = control.Background;
            ApplyInteractionBackground(control, state);
        }));
    }

    private static void ApplyInteractionBackground(Control control, ControlState state)
    {
        var isPressed = control is ButtonBase buttonBase
            ? buttonBase.IsPressed
            : control.IsMouseOver && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed;
        // Keep the press feedback, then let focused inputs stay still while typing.
        // Dropdown rows use WPF style triggers for hover, including during popup capture.
        var suppressHover = control is ComboBoxItem or TextBox { IsKeyboardFocusWithin: true };
        // The popup stays visible during its exit slide after the ComboBox releases capture.
        if (!control.IsEnabled || control is ComboBox combo &&
            (combo.IsDropDownOpen || combo.Template?.FindName("Popup", combo) is ComboPopup { IsOpen: true }) ||
            (!isPressed && (!control.IsMouseOver || suppressHover)))
        {
            // Only undo our own change. Writing the base brush unconditionally could pin a brush
            // captured before the style applied (null), e.g. when a command disables the button early.
            if (state.IsAdjusted)
            {
                // Selection may have changed while the row was pressed.
                if (control is ComboBoxItem)
                    control.InvalidateProperty(Control.BackgroundProperty);
                else
                    SetControlBrush(control, state, Control.BackgroundProperty, state.BaseBrush);
                state.IsAdjusted = false;
            }
            return;
        }

        if (!state.IsAdjusted)
        {
            state.BaseBrush = control.Background;
        }

        var adjustedBrush = control is Button button && GetIsDestructive(button)
            ? GetDestructiveBrush(state.BaseBrush, isPressed)
            : GetInteractionBrush(state.BaseBrush, isPressed);
        if (adjustedBrush is not null)
        {
            SetControlBrush(control, state, Control.BackgroundProperty, adjustedBrush);
            state.IsAdjusted = true;
        }
    }

    private static Brush? GetDestructiveBrush(Brush? baseBrush, bool isPressed)
    {
        if (baseBrush is not SolidColorBrush brush)
        {
            return null;
        }

        var danger = GetThemeColor("Theme.Danger", Color.FromRgb(200, 75, 75));
        if (isPressed)
        {
            danger = Color.FromRgb(Adjust(danger.R, -0.3), Adjust(danger.G, -0.3), Adjust(danger.B, -0.3));
        }

        return new SolidColorBrush(Color.FromArgb(brush.Color.A, danger.R, danger.G, danger.B)) { Opacity = brush.Opacity };
    }

    internal static Brush? GetInteractionBrush(Brush? background, bool isPressed) =>
        AdjustBrush(background, isPressed ? -0.12 : 0.12, isPressed);

    private static Brush? AdjustBrush(Brush? baseBrush, double adjustment, bool isPressed)
    {
        if (baseBrush is not SolidColorBrush brush)
        {
            return null;
        }

        var color = brush.Color;
        var alpha = color.A;
        if (alpha == 0)
        {
            // Transparent buttons get a faint tint of the text color, so it shows on light and dark themes.
            color = isPressed ? Colors.Black : GetThemeColor("Theme.Text", Colors.White);
            alpha = isPressed ? (byte)36 : (byte)24;
        }
        else if (IsLight(color))
        {
            // Lightening a light color barely shows, so light colors darken instead.
            adjustment = adjustment > 0 ? -adjustment * 0.6 : adjustment * 1.6;
        }

        var adjustedColor = Color.FromArgb(
            alpha,
            Adjust(color.R, adjustment),
            Adjust(color.G, adjustment),
            Adjust(color.B, adjustment));
        return new SolidColorBrush(adjustedColor) { Opacity = brush.Opacity };
    }

    private static Color GetThemeColor(string key, Color fallback) =>
        Application.Current?.TryFindResource(key) is SolidColorBrush brush ? brush.Color : fallback;

    private static bool IsLight(Color color)
    {
        static double Linear(byte c)
        {
            var s = c / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        var luminance = 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        return luminance > 0.5;
    }

    private static byte Adjust(byte component, double amount)
    {
        var adjusted = amount > 0
            ? component + (byte.MaxValue - component) * amount
            : component * (1 + amount);
        return (byte)Math.Clamp((int)Math.Round(adjusted), 0, byte.MaxValue);
    }

    private static void SetControlBrush(Control control, ControlState state, DependencyProperty property, Brush? brush)
    {
        state.IsApplying = true;
        try
        {
            control.SetCurrentValue(property, brush);
        }
        finally
        {
            state.IsApplying = false;
        }
    }

    private sealed class ControlState(Brush? baseBrush)
    {
        public Brush? BaseBrush { get; set; } = baseBrush;

        /// <summary>True while the behavior's hover/press brush is showing instead of the base brush.</summary>
        public bool IsAdjusted { get; set; }

        public bool IsApplying { get; set; }
    }

    private sealed class IconState
    {
        public Path? Icon { get; set; }

        public Brush? BaseStroke { get; set; }

        public bool IsAdjusted { get; set; }

        public bool IsApplying { get; set; }
    }
}
