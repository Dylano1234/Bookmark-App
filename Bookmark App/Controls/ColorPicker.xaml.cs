using Bookmark_App.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bookmark_App.Controls
{
    /// <summary>
    /// Hue / saturation / brightness color picker with a hex field.
    /// </summary>
    public partial class ColorPicker : UserControl
    {
        public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
            nameof(SelectedColor),
            typeof(Color),
            typeof(ColorPicker),
            new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorChanged));

        public Color SelectedColor
        {
            get => (Color)GetValue(SelectedColorProperty);
            set => SetValue(SelectedColorProperty, value);
        }

        // Kept separately from SelectedColor so hue survives while saturation or brightness is zero.
        private double _hue;
        private double _saturation;
        private double _value = 1;
        private bool _isUpdatingColor;

        public ColorPicker()
        {
            InitializeComponent();
            Loaded += (_, _) => SyncFromColor(SelectedColor);
        }

        private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var picker = (ColorPicker)d;
            if (!picker._isUpdatingColor)
                picker.SyncFromColor((Color)e.NewValue);
        }

        private void SyncFromColor(Color color)
        {
            RgbToHsv(color, out var h, out var s, out var v);
            // Grays carry no hue: keep the current one so the area does not jump to red.
            if (s > 0 && v > 0)
                _hue = h;
            _saturation = s;
            _value = v;
            UpdateVisuals(color);
        }

        private void CommitHsv()
        {
            var color = HsvToRgb(_hue, _saturation, _value);
            _isUpdatingColor = true;
            try
            {
                SelectedColor = color;
            }
            finally
            {
                _isUpdatingColor = false;
            }

            UpdateVisuals(color);
        }

        private void UpdateVisuals(Color color)
        {
            HueFill.Fill = new SolidColorBrush(HsvToRgb(_hue, 1, 1));
            Canvas.SetLeft(SvThumb, _saturation * SvArea.Width - SvThumb.Width / 2);
            Canvas.SetTop(SvThumb, (1 - _value) * SvArea.Height - SvThumb.Height / 2);
            SvThumb.Stroke = _value > 0.6 && _saturation < 0.4 ? Brushes.Black : Brushes.White;
            Canvas.SetTop(HueThumb, _hue / 360.0 * HueArea.Height - HueThumb.Height / 2);
            Preview.Background = new SolidColorBrush(color);
            if (!HexBox.IsKeyboardFocusWithin)
                HexBox.Text = ThemeColors.ToHex(color);
        }

        private void SvArea_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SvArea.CaptureMouse();
            UpdateFromSv(e.GetPosition(SvArea));
        }

        private void SvArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (SvArea.IsMouseCaptured)
                UpdateFromSv(e.GetPosition(SvArea));
        }

        private void UpdateFromSv(Point point)
        {
            _saturation = Math.Clamp(point.X / SvArea.Width, 0, 1);
            _value = 1 - Math.Clamp(point.Y / SvArea.Height, 0, 1);
            CommitHsv();
        }

        private void HueArea_MouseDown(object sender, MouseButtonEventArgs e)
        {
            HueArea.CaptureMouse();
            UpdateFromHue(e.GetPosition(HueArea));
        }

        private void HueArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (HueArea.IsMouseCaptured)
                UpdateFromHue(e.GetPosition(HueArea));
        }

        private void UpdateFromHue(Point point)
        {
            _hue = Math.Clamp(point.Y / HueArea.Height, 0, 1) * 360.0;
            if (_hue >= 360)
                _hue = 0;
            CommitHsv();
        }

        private void Area_MouseUp(object sender, MouseButtonEventArgs e)
        {
            ((UIElement)sender).ReleaseMouseCapture();
        }

        private void HexBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ApplyHexText();
                e.Handled = true;
            }
        }

        private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Apply as soon as a complete #RRGGBB is typed; shorter forms wait for Enter or focus loss.
            var text = HexBox.Text.Trim();
            if (text.TrimStart('#').Length == 6 && ThemeColors.TryParseHex(text, out var color) && color != SelectedColor)
            {
                SelectedColor = color;
            }
        }

        private void HexBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ApplyHexText();
        }

        private void ApplyHexText()
        {
            if (ThemeColors.TryParseHex(HexBox.Text, out var color))
            {
                SelectedColor = color;
            }

            HexBox.Text = ThemeColors.ToHex(SelectedColor);
        }

        private static void RgbToHsv(Color color, out double h, out double s, out double v)
        {
            var r = color.R / 255.0;
            var g = color.G / 255.0;
            var b = color.B / 255.0;
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var delta = max - min;

            h = 0;
            if (delta > 0)
            {
                if (max == r)
                    h = 60 * (((g - b) / delta) % 6);
                else if (max == g)
                    h = 60 * ((b - r) / delta + 2);
                else
                    h = 60 * ((r - g) / delta + 4);
            }

            if (h < 0)
                h += 360;
            s = max == 0 ? 0 : delta / max;
            v = max;
        }

        private static Color HsvToRgb(double h, double s, double v)
        {
            var c = v * s;
            var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
            var m = v - c;
            var (r, g, b) = (h % 360) switch
            {
                < 60 => (c, x, 0d),
                < 120 => (x, c, 0d),
                < 180 => (0d, c, x),
                < 240 => (0d, x, c),
                < 300 => (x, 0d, c),
                _ => (c, 0d, x)
            };

            return Color.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }
    }
}
