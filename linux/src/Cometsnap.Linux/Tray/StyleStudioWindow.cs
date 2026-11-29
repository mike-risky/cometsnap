using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Cometsnap.Core.Styling;
using Cometsnap.Linux.Core;
using Cometsnap.Linux.Services;
using Cometsnap.Linux.Theme;

namespace Cometsnap.Linux.Tray;

/// <summary>
/// The Style studio: builds the share-ready look piece by piece (corners, border, drop shadow,
/// laser/neon glow, backdrop) with a big live preview. Every change applies and saves at once.
/// </summary>
public sealed class StyleStudioWindow : StudioWindow
{
    private readonly CometApp _app;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform };
    private readonly DispatcherTimer _debounce;
    private int _version;
    private bool _onLastCapture;

    /// <summary>Raised (debounced) after a change, so Settings can refresh its small preview.</summary>
    public event Action? StyleChanged;

    private SnapStyle St => _app.Settings.SnapStyle;

    public StyleStudioWindow(CometApp app)
    {
        _app = app;
        _app.Settings.SnapStyle ??= new SnapStyle();
        Title = T("Style studio");
        Width = 1040;
        Height = 720;
        MinWidth = 720;
        MinHeight = 480;
        Background = SpaceTheme.VoidBrush;
        Foreground = SpaceTheme.StarWhiteBrush;
        FontFamily = SpaceTheme.UiFont;
        Icon = new WindowIcon(SpaceTheme.Logo);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Render(); _app.SaveSettings(); StyleChanged?.Invoke(); };
        Closed += (_, _) => { _debounce.Stop(); _app.SaveSettings(); StyleChanged?.Invoke(); };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,420") };
        grid.Children.Add(PreviewPane());
        var scroll = new ScrollViewer { Content = _controls, Background = SpaceTheme.NebulaBrush };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(scroll);
        Content = grid;
        BuildControls();
        Render();
    }

    // ------------------------------------------------------------------ preview

    private Control PreviewPane()
    {
        var dock = new DockPanel { Margin = new Thickness(22) };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 14), Spacing = 4 };
        head.Children.Add(new TextBlock { Text = T("Style studio").ToUpperInvariant(), FontFamily = SpaceTheme.DisplayFont, FontSize = 26, Foreground = SpaceTheme.SunBrush });
        head.Children.Add(Hint(T("Mix corners, border, shadow, glow and backdrop. Sizes are in pixels of the capture. Every change is saved right away.")));
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var under = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        under.Children.Add(new TextBlock { Text = T("Preview on"), FontSize = 12, Foreground = SpaceTheme.DustBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 6) });
        Border? sample = null, last = null;
        void PaintChips() { Paint(sample!, !_onLastCapture); Paint(last!, _onLastCapture); }
        sample = Chip(T("Sample"), () => { _onLastCapture = false; PaintChips(); Render(); });
        last = Chip(T("Your last capture"), () => { _onLastCapture = true; PaintChips(); Render(); });
        under.Children.Add(sample);
        if (_app.LastRawCapture is not null) under.Children.Add(last);
        PaintChips();
        DockPanel.SetDock(under, Dock.Bottom);
        dock.Children.Add(under);

        dock.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12), BorderBrush = SpaceTheme.NavyLightBrush, BorderThickness = new Thickness(1),
            Background = Checker(), Padding = new Thickness(20), Child = _preview,
        });
        return dock;
    }

    /// <summary>A checkerboard, so see-through corners and shadows show as such.</summary>
    internal static IBrush Checker() => new DrawingBrush
    {
        TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
        Drawing = new DrawingGroup
        {
            Children =
            {
                new GeometryDrawing { Brush = SpaceTheme.NavyBrush, Geometry = new RectangleGeometry(new Rect(0, 0, 16, 16)) },
                new GeometryDrawing { Brush = SpaceTheme.WithAlpha(Colors.White, 0x14), Geometry = Geometry.Parse("M0,0 H8 V8 H0 Z M8,8 H16 V16 H8 Z") },
            },
        },
    };

    protected override void Changed() { _debounce.Stop(); _debounce.Start(); }

    /// <summary>Renders off the UI thread; only the newest render is shown.</summary>
    private void Render()
    {
        var version = ++_version;
        var style = St.Clone();
        var last = _onLastCapture ? _app.LastRawCapture : null;
        Task.Run(() =>
        {
            if (last is null) return StylePreview.Render(style);
            var scale = Math.Min(1.0, 1100.0 / Math.Max(last.PixelSize.Width, last.PixelSize.Height));
            var source = scale < 1
                ? last.CreateScaledBitmap(new PixelSize(Math.Max(1, (int)(last.PixelSize.Width * scale)), Math.Max(1, (int)(last.PixelSize.Height * scale))))
                : last;
            return SnapStyler.Apply(source, style, scale);
        }).ContinueWith(t =>
        {
            if (t.IsFaulted) { Log.Error("Style preview failed", t.Exception!); return; }
            Dispatcher.UIThread.Post(() => { if (version == _version) _preview.Source = t.Result; });
        });
    }

    // ------------------------------------------------------------------ controls

    /// <summary>English names of the presets, written out so the translation check sees them.</summary>
    internal static string PresetName(string id) => id switch
    {
        "clean" => T("Clean"),
        "showcase" => T("Showcase"),
        "frosted" => T("Frosted"),
        "neon" => T("Neon"),
        "laser" => T("Laser"),
        "comet" => T("Comet"),
        "polaroid" => T("Polaroid"),
        _ => id,
    };

    private static string BackdropName(StyleBackdrop b) => b switch
    {
        StyleBackdrop.None => T("None"),
        StyleBackdrop.Color => T("Color"),
        StyleBackdrop.Gradient => T("Gradient"),
        StyleBackdrop.Blur => T("Blurred capture"),
        StyleBackdrop.Space => T("Deep space"),
        _ => b.ToString(),
    };

    private void BuildControls()
    {
        _controls.Children.Clear();
        _controls.Children.Add(Section(T("Start from")));
        _controls.Children.Add(Hint(T("A starting point. Then change anything below.")));
        var presets = new WrapPanel();
        foreach (var (id, _) in SnapStylePresets.All)
        {
            var pid = id;
            var chip = Chip(PresetName(pid), () =>
            {
                _app.Settings.SnapStyle = SnapStylePresets.Get(pid);
                BuildControls();
                Changed();
            });
            Paint(chip, false);
            presets.Children.Add(chip);
        }
        _controls.Children.Add(presets);

        _controls.Children.Add(Section(T("Corners")));
        _controls.Children.Add(Slider(T("Radius"), 0, 80, St.CornerRadius, v => St.CornerRadius = v));
        _controls.Children.Add(Hint(T("0 = square corners.")));

        var border = Group(T("Border"), St.Border, v => St.Border = v);
        border.Children.Add(Slider(T("Width"), 1, 40, St.BorderWidth, v => St.BorderWidth = v));
        border.Children.Add(ColorRow(T("Color"), St.BorderColor, v => St.BorderColor = v));

        var shadow = Group(T("Drop shadow"), St.Shadow, v => St.Shadow = v);
        shadow.Children.Add(Slider(T("Left / right"), -80, 80, St.ShadowX, v => St.ShadowX = v));
        shadow.Children.Add(Slider(T("Up / down"), -80, 80, St.ShadowY, v => St.ShadowY = v));
        shadow.Children.Add(Slider(T("Blur"), 0, 120, St.ShadowBlur, v => St.ShadowBlur = v));
        shadow.Children.Add(Slider(T("Opacity"), 0, 100, St.ShadowOpacity, v => St.ShadowOpacity = v, "%"));
        shadow.Children.Add(ColorRow(T("Color"), St.ShadowColor, v => St.ShadowColor = v));

        var glow = Group(T("Glow (laser or neon)"), St.Glow, v => St.Glow = v);
        glow.Children.Add(Hint(T("Small = a sharp laser line. Big = a soft neon halo.")));
        glow.Children.Add(Slider(T("Size"), 1, 120, St.GlowSize, v => St.GlowSize = v));
        glow.Children.Add(Slider(T("Strength"), 0, 100, St.GlowStrength, v => St.GlowStrength = v, "%"));
        glow.Children.Add(ColorRow(T("Color"), St.GlowColor, v => St.GlowColor = v));

        _controls.Children.Add(Section(T("Backdrop")));
        var body = new StackPanel { Spacing = 4 };
        void BuildBackdrop()
        {
            body.Children.Clear();
            var chips = new WrapPanel();
            foreach (var b in Enum.GetValues<StyleBackdrop>())
            {
                var kind = b;
                var chip = Chip(BackdropName(kind), () => { St.Backdrop = kind; BuildBackdrop(); Changed(); });
                Paint(chip, St.Backdrop == kind);
                chips.Children.Add(chip);
            }
            body.Children.Add(chips);
            if (St.Backdrop == StyleBackdrop.None)
            {
                body.Children.Add(Hint(T("See-through: just the capture with its shadow and glow (PNG keeps it).")));
                return;
            }
            body.Children.Add(Slider(T("Space around"), 0, 240, St.Padding, v => St.Padding = v));
            if (St.Backdrop is StyleBackdrop.Color or StyleBackdrop.Gradient or StyleBackdrop.Space)
                body.Children.Add(ColorRow(St.Backdrop == StyleBackdrop.Color ? T("Color") : T("First color"), St.BackdropColor, v => St.BackdropColor = v));
            if (St.Backdrop is StyleBackdrop.Gradient or StyleBackdrop.Space)
                body.Children.Add(ColorRow(T("Second color"), St.BackdropColor2, v => St.BackdropColor2 = v));
        }
        BuildBackdrop();
        _controls.Children.Add(body);
    }

}
