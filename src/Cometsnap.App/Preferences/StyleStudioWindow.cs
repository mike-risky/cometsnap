using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Cometsnap.App.Theme;
using Cometsnap.Core.Localization;
using Cometsnap.Core.Native;
using Cometsnap.Core.Settings;
using Cometsnap.Core.Styling;

namespace Cometsnap.App.Preferences;

/// <summary>
/// The Style studio: builds the share-ready look piece by piece (corners, border, drop shadow,
/// laser/neon glow, backdrop) with a big live preview. Every change applies and saves right away.
/// </summary>
public sealed class StyleStudioWindow : StudioWindow
{
    private readonly CometApp _app;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform };
    private readonly DispatcherTimer _debounce;
    private int _version;
    private bool _onLastCapture;

    /// <summary>Raised (debounced) after the style changed, so Settings can refresh its small preview.</summary>
    public event Action? StyleChanged;

    private AppSettings S => _app.Settings;
    private SnapStyle St => S.SnapStyle;

    public StyleStudioWindow(CometApp app)
    {
        _app = app;
        S.SnapStyle ??= new SnapStyle();
        Title = L.T("Style studio");
        Width = 1080;
        Height = 760;
        MinWidth = 760;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = SpaceTheme.VoidBrush;
        Foreground = SpaceTheme.StarWhiteBrush;
        FontFamily = SpaceTheme.UiFont;
        FontSize = 14;
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/cometsnap.ico")); }
        catch { /* fine without */ }
        SourceInitialized += (_, _) =>
        {
            var dark = 1;
            Win32.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, Win32.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        };
        _debounce = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(45) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Render(); _app.TrySaveSettings(); StyleChanged?.Invoke(); };
        Closed += (_, _) => { _debounce.Stop(); _app.TrySaveSettings(); StyleChanged?.Invoke(); };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) });
        grid.Children.Add(PreviewPane());
        var scroll = new ScrollViewer { Content = _controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = SpaceTheme.NebulaBrush };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(scroll);
        Content = grid;
        BuildControls();
        Render();
    }

    // ------------------------------------------------------------------ preview

    private UIElement PreviewPane()
    {
        var dock = new DockPanel { Margin = new Thickness(24) };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new TextBlock { Text = L.T("Style studio").ToUpper(L.Culture), FontFamily = SpaceTheme.DisplayFont, FontSize = 26, Foreground = SpaceTheme.StarWhiteBrush });
        head.Children.Add(new TextBlock
        {
            Text = L.T("Mix corners, border, shadow, glow and backdrop. Sizes are in pixels of the capture. Every change is saved right away."),
            Foreground = SpaceTheme.DustBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
        });
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var under = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        under.Children.Add(new TextBlock { Text = L.T("Preview on"), Foreground = SpaceTheme.DustBrush, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 8) });
        Border? sampleChip = null, lastChip = null;
        void PaintChips()
        {
            Paint(sampleChip!, !_onLastCapture);
            Paint(lastChip!, _onLastCapture);
        }
        sampleChip = Chip(L.T("Sample"), () => { _onLastCapture = false; PaintChips(); Render(); });
        lastChip = Chip(L.T("Your last capture"), () => { _onLastCapture = true; PaintChips(); Render(); });
        under.Children.Add(sampleChip);
        if (_app.Capture.LastRawCapture is not null) under.Children.Add(lastChip);
        PaintChips();
        DockPanel.SetDock(under, Dock.Bottom);
        dock.Children.Add(under);

        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.HighQuality);
        dock.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12), BorderBrush = SpaceTheme.NavyLightBrush, BorderThickness = new Thickness(1),
            Background = StyleSample.Checker(), Padding = new Thickness(20), Child = _preview,
        });
        return dock;
    }

    protected override void Changed() { _debounce.Stop(); _debounce.Start(); }

    /// <summary>Renders the preview off the UI thread; only the newest render is shown.</summary>
    private void Render()
    {
        var version = ++_version;
        var style = St.Clone();
        var source = StyleSample.Sample;
        var scale = 1.0;
        if (_onLastCapture && _app.Capture.LastRawCapture is { } last)
        {
            // Big captures are shrunk for the preview; the style shrinks with them so it looks the same.
            scale = Math.Min(1.0, 1100.0 / Math.Max(last.PixelWidth, last.PixelHeight));
            source = scale < 1 ? StyleSample.Shrink(last, scale) : last;
        }
        Task.Run(() => StyledBitmaps.Apply(source, style, scale)).ContinueWith(t =>
        {
            if (version != _version || t.Result is null) return;
            _preview.Source = t.Result;
        }, CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.FromCurrentSynchronizationContext());
    }

    // ------------------------------------------------------------------ controls

    /// <summary>English names of the presets, here so the translation check sees them.</summary>
    internal static string PresetName(string id) => id switch
    {
        "clean" => L.T("Clean"),
        "showcase" => L.T("Showcase"),
        "frosted" => L.T("Frosted"),
        "neon" => L.T("Neon"),
        "laser" => L.T("Laser"),
        "comet" => L.T("Comet"),
        "polaroid" => L.T("Polaroid"),
        _ => id,
    };

    private static string BackdropName(StyleBackdrop b) => b switch
    {
        StyleBackdrop.None => L.T("None"),
        StyleBackdrop.Color => L.T("Color"),
        StyleBackdrop.Gradient => L.T("Gradient"),
        StyleBackdrop.Blur => L.T("Blurred capture"),
        StyleBackdrop.Space => L.T("Deep space"),
        _ => b.ToString(),
    };

    private void BuildControls()
    {
        _controls.Children.Clear();

        Section(L.T("Start from"));
        _controls.Children.Add(Hint(L.T("A starting point. Then change anything below.")));
        var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var (id, _) in SnapStylePresets.All)
        {
            var pid = id;
            var chip = Chip(PresetName(pid), () =>
            {
                S.SnapStyle = SnapStylePresets.Get(pid);
                BuildControls();
                Changed();
            });
            Paint(chip, false);
            presets.Children.Add(chip);
        }
        _controls.Children.Add(presets);

        // ---- corners
        Section(L.T("Corners"));
        _controls.Children.Add(Slider(L.T("Radius"), 0, 80, St.CornerRadius, v => St.CornerRadius = v));
        _controls.Children.Add(Hint(L.T("0 = square corners.")));

        // ---- border
        var border = Group(L.T("Border"), St.Border, v => St.Border = v);
        border.Children.Add(Slider(L.T("Width"), 1, 40, St.BorderWidth, v => St.BorderWidth = v));
        border.Children.Add(ColorRow(L.T("Color"), St.BorderColor, v => St.BorderColor = v));

        // ---- shadow
        var shadow = Group(L.T("Drop shadow"), St.Shadow, v => St.Shadow = v);
        shadow.Children.Add(Slider(L.T("Left / right"), -80, 80, St.ShadowX, v => St.ShadowX = v));
        shadow.Children.Add(Slider(L.T("Up / down"), -80, 80, St.ShadowY, v => St.ShadowY = v));
        shadow.Children.Add(Slider(L.T("Blur"), 0, 120, St.ShadowBlur, v => St.ShadowBlur = v));
        shadow.Children.Add(Slider(L.T("Opacity"), 0, 100, St.ShadowOpacity, v => St.ShadowOpacity = v, "%"));
        shadow.Children.Add(ColorRow(L.T("Color"), St.ShadowColor, v => St.ShadowColor = v));

        // ---- glow
        var glow = Group(L.T("Glow (laser or neon)"), St.Glow, v => St.Glow = v);
        glow.Children.Add(Hint(L.T("Small = a sharp laser line. Big = a soft neon halo.")));
        glow.Children.Add(Slider(L.T("Size"), 1, 120, St.GlowSize, v => St.GlowSize = v));
        glow.Children.Add(Slider(L.T("Strength"), 0, 100, St.GlowStrength, v => St.GlowStrength = v, "%"));
        glow.Children.Add(ColorRow(L.T("Color"), St.GlowColor, v => St.GlowColor = v));

        // ---- backdrop
        Section(L.T("Backdrop"));
        var backdropBody = new StackPanel();
        void BuildBackdrop()
        {
            backdropBody.Children.Clear();
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var b in Enum.GetValues<StyleBackdrop>())
            {
                var kind = b;
                var chip = Chip(BackdropName(kind), () => { St.Backdrop = kind; BuildBackdrop(); Changed(); });
                Paint(chip, St.Backdrop == kind);
                chips.Children.Add(chip);
            }
            backdropBody.Children.Add(chips);
            if (St.Backdrop == StyleBackdrop.None)
            {
                backdropBody.Children.Add(Hint(L.T("See-through: just the capture with its shadow and glow (PNG keeps it).")));
                return;
            }
            backdropBody.Children.Add(Slider(L.T("Space around"), 0, 240, St.Padding, v => St.Padding = v));
            if (St.Backdrop is StyleBackdrop.Color or StyleBackdrop.Gradient or StyleBackdrop.Space)
                backdropBody.Children.Add(ColorRow(St.Backdrop == StyleBackdrop.Color ? L.T("Color") : L.T("First color"), St.BackdropColor, v => St.BackdropColor = v));
            if (St.Backdrop is StyleBackdrop.Gradient or StyleBackdrop.Space)
                backdropBody.Children.Add(ColorRow(L.T("Second color"), St.BackdropColor2, v => St.BackdropColor2 = v));
        }
        BuildBackdrop();
        _controls.Children.Add(backdropBody);
    }

}

/// <summary>The pretend screenshot used by style previews, plus small helpers shared with Settings.</summary>
internal static class StyleSample
{
    private static BitmapSource? _sample;

    /// <summary>A little app window at real pixel size (frozen, so any thread can read it).</summary>
    public static BitmapSource Sample => _sample ??= Draw();

    /// <summary>A checkerboard, so see-through corners and shadows show as such.</summary>
    public static Brush Checker()
    {
        var checker = new DrawingBrush
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing(SpaceTheme.WithAlpha(Colors.White, 0x14), null, Geometry.Parse("M0,0 H8 V8 H0 Z M8,8 H16 V16 H8 Z")),
        };
        checker.Freeze();
        return checker;
    }

    public static BitmapSource Shrink(BitmapSource image, double scale)
    {
        var small = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        var copy = new WriteableBitmap(small);
        copy.Freeze();
        return copy;
    }

    private static BitmapSource Draw()
    {
        const int w = 640, h = 380;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xF7, 0xF8, 0xFC)), null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xE6, 0xE9, 0xF3)), null, new Rect(0, 0, w, 44));
            var dots = new[] { Color.FromRgb(0xE2, 0x55, 0x3A), Color.FromRgb(0xFF, 0xD6, 0x0A), Color.FromRgb(0x3D, 0x6B, 0xFF) };
            for (var i = 0; i < 3; i++) dc.DrawEllipse(new SolidColorBrush(dots[i]), null, new Point(24 + i * 22, 22), 7, 7);
            var ink = new SolidColorBrush(Color.FromRgb(0x07, 0x11, 0x3A));
            dc.DrawRoundedRectangle(ink, null, new Rect(36, 76, 260, 26), 6, 6);
            var soft = new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xE3));
            for (var i = 0; i < 4; i++) dc.DrawRoundedRectangle(soft, null, new Rect(36, 126 + i * 30, 300 - i * 40, 14), 7, 7);
            dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x3D, 0x6B, 0xFF), Color.FromRgb(0xE2, 0x55, 0x3A), 45), null, new Rect(376, 76, 228, 166), 12, 12);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0xD6, 0x0A)), null, new Point(490, 159), 34, 34);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xE2, 0x55, 0x3A)), null, new Rect(36, 280, 140, 44), 10, 10);
            dc.DrawRoundedRectangle(soft, null, new Rect(376, 270, 228, 14), 7, 7);
            dc.DrawRoundedRectangle(soft, null, new Rect(376, 300, 170, 14), 7, 7);
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
