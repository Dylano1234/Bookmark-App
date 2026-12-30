using Bookmark_App.Settings;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bookmark_App.Views;

public sealed class SmoothScrollViewer : ScrollViewer
{
    private const double SingleTickMs = 300;
    private const double FastScrollMs = 75;
    private double durationMs;
    private readonly Stopwatch elapsed = new();
    private double lastFrameMs;
    private double segmentStartMs;
    private double start;
    private double target;
    private double lastOffset;

    public SmoothScrollViewer()
    {
        IsVisibleChanged += (_, _) => { if (!IsVisible) Stop(); };
        Unloaded += (_, _) => Stop();
    }

    public void ResetScroll()
    {
        // A reset at offset zero won't raise ScrollChanged before the first frame.
        Stop();
        ScrollToHome();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        var lines = SystemParameters.WheelScrollLines;
        var smooth = AppSettingsStore.Current.SmoothScrolling && SystemParameters.ClientAreaAnimation;
        var dropdown = TemplatedParent is ComboBox;
        if ((!smooth && !dropdown) || ScrollInfo is not ScrollContentPresenter || lines <= 0 || e.Delta == 0)
        {
            Stop();
            base.OnMouseWheel(e);
            return;
        }

        e.Handled = true;
        // WPF physical scrolling moves 16 DIPs per configured line, once per event.
        // Accumulate against the destination so rapid wheel input loses no steps.
        // Dropdowns formerly scrolled by whole items. Use their rendered height
        // to retain the same wheel distance while allowing fractional offsets.
        var lineHeight = dropdown && Content is StackPanel { Children.Count: > 0 } rows
            ? rows.ActualHeight / rows.Children.Count
            : 16d;
        var tickDistance = lineHeight * lines;
        var destination = Math.Clamp((elapsed.IsRunning ? target : VerticalOffset) - Math.Sign(e.Delta) * tickDistance,
            0, ScrollableHeight);
        if (!smooth)
        {
            Stop();
            ScrollInfo.SetVerticalOffset(destination);
            return;
        }
        // A spinning wheel keeps sending events after the destination hits an edge.
        // Let the existing slide finish instead of restarting its slow tail.
        if (elapsed.IsRunning && destination == target) return;

        start = lastOffset = VerticalOffset;
        target = destination;
        if (start == target)
        {
            Stop();
            return;
        }

        // Ease single ticks gently and reach full speed at four pending ticks.
        var pendingTicks = Math.Abs(target - start) / tickDistance;
        var blend = Math.Clamp((pendingTicks - 1) / 3, 0, 1);
        durationMs = SingleTickMs + (FastScrollMs - SingleTickMs) * blend;
        if (!elapsed.IsRunning)
        {
            CompositionTarget.Rendering += RenderFrame;
            elapsed.Restart();
            lastFrameMs = 0;
        }
        // Events between frames share the same starting position and timestamp.
        segmentStartMs = lastFrameMs;
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (ScrollInfo == null || Math.Abs(VerticalOffset - lastOffset) > 0.001)
        {
            // A scrollbar drag, keyboard command or page change took over.
            Stop();
            return;
        }

        lastFrameMs = elapsed.Elapsed.TotalMilliseconds;
        var t = Math.Min(1, (lastFrameMs - segmentStartMs) / durationMs);
        lastOffset = target + (start - target) * Math.Pow(1 - t, 3);
        ScrollInfo.SetVerticalOffset(lastOffset);
        if (t >= 1) Stop();
    }

    private void Stop()
    {
        if (!elapsed.IsRunning) return;
        CompositionTarget.Rendering -= RenderFrame;
        elapsed.Reset();
    }
}
