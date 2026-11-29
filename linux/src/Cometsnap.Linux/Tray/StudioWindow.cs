using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Cometsnap.Core.Styling;
using Cometsnap.Linux.Theme;

namespace Cometsnap.Linux.Tray;

/// <summary>
/// The building blocks shared by the studio windows (Style studio, QR code maker): section
/// titles, on/off groups, sliders with number boxes, color rows and chips.
/// </summary>
public abstract class StudioWindow : Window
{
    protected readonly StackPanel _controls = new() { Margin = new Thickness(22, 8, 22, 22), Spacing = 4 };

    /// <summary>Something changed: redraw (debounced) and save.</summary>
    protected abstract void Changed();

    // ------------------------------------------------------------------ building blocks

    protected static Control Section(string text) => new TextBlock
    {
        Text = text.ToUpperInvariant(), FontFamily = SpaceTheme.HeadingFont, FontSize = 14, Foreground = SpaceTheme.DustBrush, Margin = new Thickness(0, 16, 0, 4),
    };

    protected static TextBlock Hint(string text) => new() { Text = text, FontSize = 11, Foreground = SpaceTheme.DustBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };

    /// <summary>A section with an on/off box in its title; the returned panel holds its settings and dims when off.</summary>
    protected StackPanel Group(string title, bool value, Action<bool> set)
    {
        var box = new CheckBox
        {
            IsChecked = value, Margin = new Thickness(0, 14, 0, 2),
            Content = new TextBlock { Text = title.ToUpperInvariant(), FontFamily = SpaceTheme.HeadingFont, FontSize = 14, Foreground = SpaceTheme.DustBrush },
        };
        var body = new StackPanel { Spacing = 4 };
        void Apply() { body.Opacity = box.IsChecked == true ? 1 : 0.4; body.IsHitTestVisible = box.IsChecked == true; }
        Apply();
        box.IsCheckedChanged += (_, _) => { set(box.IsChecked == true); Apply(); Changed(); };
        _controls.Children.Add(box);
        _controls.Children.Add(body);
        return body;
    }

    /// <summary>A labelled slider with a number box (type any value in range).</summary>
    protected Control Slider(string title, int min, int max, int value, Action<int> set, string unit = "px")
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("108,*,60,26") };
        grid.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var slider = new Slider
        {
            Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), IsSnapToTickEnabled = true, TickFrequency = 1,
            SmallChange = 1, LargeChange = 10, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(slider, 1);
        grid.Children.Add(slider);
        var box = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture), FontSize = 13, MinHeight = 28, Padding = new Thickness(6, 3), HorizontalContentAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(box, 2);
        grid.Children.Add(box);
        var u = new TextBlock { Text = unit, FontSize = 12, Foreground = SpaceTheme.DustBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
        Grid.SetColumn(u, 3);
        grid.Children.Add(u);

        var v = Math.Clamp(value, min, max);
        var syncing = false;
        void SetValue(int n)
        {
            n = Math.Clamp(n, min, max);
            if (n == v) return;
            v = n;
            set(n);
            Changed();
        }
        slider.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty || syncing) return;
            var n = (int)Math.Round(slider.Value);
            syncing = true;
            box.Text = n.ToString(CultureInfo.InvariantCulture);
            syncing = false;
            SetValue(n);
        };
        box.TextChanged += (_, _) =>
        {
            if (syncing || !int.TryParse(box.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n < min || n > max) return;
            syncing = true;
            slider.Value = n;
            syncing = false;
            SetValue(n);
        };
        box.LostFocus += (_, _) => box.Text = v.ToString(CultureInfo.InvariantCulture);
        return grid;
    }

    /// <summary>A color: palette swatches, a hex box, and hue / saturation / brightness sliders for any color.</summary>
    protected Control ColorRow(string title, string value, Action<string> set)
    {
        var stack = new StackPanel { Spacing = 6, Margin = new Thickness(0, 2, 0, 8) };
        var current = StyleColors.Normalize(value, "#FFFFFF");
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("108,Auto,Auto,*") };
        top.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        var big = new Border { Width = 30, Height = 26, CornerRadius = new CornerRadius(6), BorderBrush = SpaceTheme.StarWhiteBrush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        Grid.SetColumn(big, 1);
        top.Children.Add(big);
        var box = new TextBox { Width = 92, FontSize = 13, MinHeight = 28, Padding = new Thickness(6, 3), FontFamily = new FontFamily("DejaVu Sans Mono, monospace") };
        Grid.SetColumn(box, 2);
        top.Children.Add(box);
        var more = new TextBlock { Text = "🎨 " + T("Any color"), FontSize = 12, Foreground = SpaceTheme.DustBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        Grid.SetColumn(more, 3);
        top.Children.Add(more);
        stack.Children.Add(top);

        var swatches = new WrapPanel { Margin = new Thickness(108, 0, 0, 0) };
        var chips = new List<(Border Chip, string Hex)>();
        Action<string> pick = _ => { };
        var typing = false;
        var fromHsv = false;
        foreach (var hex in StyleColors.Palette)
        {
            var h = hex;
            var chip = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 6, 6), Background = new ImmutableSolidColorBrush(ToColor(StyleColors.Parse(h, 0))), Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(chip, h);
            chip.PointerPressed += (_, e) => { e.Handled = true; pick(h); };
            chips.Add((chip, h));
            swatches.Children.Add(chip);
        }
        stack.Children.Add(swatches);

        // hue / saturation / brightness: every color there is
        var hsv = new StackPanel { Spacing = 2, Margin = new Thickness(108, 0, 0, 0), IsVisible = false };
        var (h0, s0, v0) = ToHsv(StyleColors.Parse(current, 0xFFFFFF));
        var hue = HsvSlider(0, 359, h0);
        var sat = HsvSlider(0, 100, s0 * 100);
        var bri = HsvSlider(0, 100, v0 * 100);
        foreach (var (label, sl) in new[] { (T("Hue"), hue), (T("Saturation"), sat), (T("Brightness"), bri) })
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("90,*") };
            row.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = SpaceTheme.DustBrush, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(sl, 1);
            row.Children.Add(sl);
            hsv.Children.Add(row);
        }
        stack.Children.Add(hsv);
        void HsvChanged()
        {
            if (fromHsv) return;
            fromHsv = true;
            Apply(StyleColors.Hex(FromHsv(hue.Value, sat.Value / 100, bri.Value / 100)));
            fromHsv = false;
        }
        foreach (var sl in new[] { hue, sat, bri })
            sl.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) HsvChanged(); };
        void Toggle(object? s, PointerPressedEventArgs e) { e.Handled = true; hsv.IsVisible = !hsv.IsVisible; }
        big.PointerPressed += Toggle;
        more.PointerPressed += Toggle;

        void Show()
        {
            big.Background = new ImmutableSolidColorBrush(ToColor(StyleColors.Parse(current, 0)));
            if (!typing) box.Text = current;
            foreach (var (chip, h) in chips)
            {
                var on = string.Equals(h, current, StringComparison.OrdinalIgnoreCase);
                chip.BorderBrush = on ? SpaceTheme.SunBrush : SpaceTheme.NavyLightBrush;
                chip.BorderThickness = new Thickness(on ? 3 : 1);
            }
            if (!fromHsv)
            {
                var (hh, ss, vv) = ToHsv(StyleColors.Parse(current, 0));
                fromHsv = true;
                hue.Value = hh; sat.Value = ss * 100; bri.Value = vv * 100;
                fromHsv = false;
            }
        }
        void Apply(string hex)
        {
            var n = StyleColors.Normalize(hex, current);
            if (n == current) { Show(); return; }
            current = n;
            set(n);
            Show();
            Changed();
        }
        box.TextChanged += (_, _) =>
        {
            if (!box.IsFocused) return;
            var t = box.Text?.Trim().TrimStart('#') ?? "";
            if (t.Length != 6 || StyleColors.TryParse(t) is null) return;
            typing = true;
            Apply(t);
            typing = false;
        };
        box.LostFocus += (_, _) => box.Text = current;
        pick = Apply;
        Show();
        return stack;
    }

    protected static Slider HsvSlider(double min, double max, double value) => new()
    {
        Minimum = min, Maximum = max, Value = value, SmallChange = 1, LargeChange = 10, Margin = new Thickness(0, -6, 10, -6),
    };

    protected static Border Chip(string text, Action click)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 6), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = text, FontSize = 13 }, Cursor = new Cursor(StandardCursorType.Hand),
        };
        b.PointerEntered += (_, _) => { if (b.Tag is not true) b.Background = SpaceTheme.HoverBrush; };
        b.PointerExited += (_, _) => { if (b.Tag is not true) b.Background = SpaceTheme.NavyBrush; };
        b.PointerPressed += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    protected static void Paint(Border chip, bool on)
    {
        chip.Tag = on;
        chip.Background = on ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyBrush;
        chip.BorderBrush = on ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyLightBrush;
        if (chip.Child is TextBlock t) t.FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
    }

    // ------------------------------------------------------------------ colors

    protected static Color ToColor(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    protected static (double H, double S, double V) ToHsv(uint rgb)
    {
        double r = ((rgb >> 16) & 0xFF) / 255.0, g = ((rgb >> 8) & 0xFF) / 255.0, b = (rgb & 0xFF) / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var d = max - Math.Min(r, Math.Min(g, b));
        double h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }

    protected static uint FromHsv(double h, double s, double v)
    {
        var c = v * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = v - c;
        var (r, g, b) = (h % 360) switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        static uint B(double t) => (uint)Math.Clamp(Math.Round(t * 255), 0, 255);
        return (B(r + m) << 16) | (B(g + m) << 8) | B(b + m);
    }
}
