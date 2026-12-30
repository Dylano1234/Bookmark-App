using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Bookmark_App;

public sealed class ComboPopup : Popup
{
    public static readonly DependencyProperty ExpandedProperty = DependencyProperty.Register(
        nameof(Expanded), typeof(bool), typeof(ComboPopup),
        new PropertyMetadata(false, (sender, _) => ((ComboPopup)sender).UpdateExpansion()));

    public bool Expanded
    {
        get => (bool)GetValue(ExpandedProperty);
        set => SetValue(ExpandedProperty, value);
    }

    private readonly TranslateTransform slide = new();
    public RotateTransform ChevronRotation { get; } = new();
    private int direction;

    private Border? surface;

    internal void SlideIn(UIElement menu, Border field, bool above)
    {
        surface = field;
        direction = above ? 1 : -1;
        menu.RenderTransform = slide;
        SetJoiningRadius(0);
        Animate(direction * Child.RenderSize.Height, 0);
    }

    private const double Radius = 5;

    private void SetJoiningRadius(double radius)
    {
        if (surface != null)
            surface.CornerRadius = direction > 0
                ? new CornerRadius(radius, radius, Radius, Radius)
                : new CornerRadius(Radius, Radius, radius, radius);
    }

    private void UpdateExpansion()
    {
        // Keep the popup window alive for the exit slide only. The ComboBox
        // releases focus and mouse capture as soon as the user closes it.
        IsHitTestVisible = Expanded;
        if (!IsOpen)
        {
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            IsOpen = Expanded;
            return;
        }

        Animate(slide.Y, Expanded ? 0 : direction * Child.RenderSize.Height);
    }

    private void Animate(double from, double to)
    {
        var distance = Math.Abs(to - from);
        if (!SystemParameters.ClientAreaAnimation || distance < 0.01)
        {
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            ChevronRotation.Angle = Expanded ? 180 : 0;
            if (Expanded) SetJoiningRadius(0);
            IsOpen = Expanded;
            return;
        }

        // Reversing mid-slide should cover only the remaining distance.
        var duration = TimeSpan.FromMilliseconds(150 * distance / Math.Max(1, Child.RenderSize.Height));
        var animation = new DoubleAnimation(from, to, duration);
        var opening = Expanded;
        var startAngle = ChevronRotation.Angle;
        var endAngle = opening ? 180 : 0;
        animation.CurrentTimeInvalidated += (sender, _) =>
        {
            if (sender is not Clock { CurrentProgress: double progress } || !IsOpen || Expanded != opening)
                return;

            ChevronRotation.Angle = startAngle + (endAngle - startAngle) * progress;

            // Match the inset of the menu's circular edge where it crosses the field.
            // The join stays square until the last corner's worth of menu is visible.
            var visible = Child.RenderSize.Height - Math.Abs(from + (to - from) * progress);
            var offset = Math.Clamp(Radius - visible, 0, Radius);
            SetJoiningRadius(Radius - Math.Sqrt(Radius * Radius - offset * offset));
        };
        if (!Expanded)
            animation.Completed += (_, _) => { if (!Expanded) IsOpen = false; };
        slide.BeginAnimation(TranslateTransform.YProperty, animation);
    }
}
