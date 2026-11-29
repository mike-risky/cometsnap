using System.Windows.Media;

namespace Cometsnap.App.Theme;

/// <summary>
/// The "Electric" brand palette (see assets/BRAND.md).
/// Blue is for the tool (selection, focus); fire colors are for the brand (primary buttons, celebrations).
/// </summary>
public static class SpaceTheme
{
    /// <summary>
    /// Minimal mode: a neutral graphite palette and plain fonts instead of the space look.
    /// Windows built after a switch pick up the new colors (the tray panel, the card and the
    /// menus are rebuilt right away).
    /// </summary>
    public static bool Minimal { get; set; }

    private static readonly Palette Space = new(
        Void: Color.FromRgb(0x07, 0x11, 0x3A),        // night
        Navy: Color.FromRgb(0x0F, 0x1D, 0x57),        // surface
        NavyLight: Color.FromRgb(0x22, 0x34, 0x8A),   // line
        CometBlue: Color.FromRgb(0x3D, 0x6B, 0xFF),   // blue: UI accent
        Terracotta: Color.FromRgb(0xE2, 0x55, 0x3A),  // primary buttons
        FlameOrange: Color.FromRgb(0xF0, 0x96, 0x25),
        Sun: Color.FromRgb(0xFF, 0xD6, 0x0A),         // yellow: size tag, celebrations
        StarWhite: Color.FromRgb(0xFF, 0xFF, 0xFF),   // text
        Dust: Color.FromRgb(0xA9, 0xB6, 0xF0));       // muted text

    /// <summary>Minimal mode: graphite surfaces, one calm blue accent, plain white text.</summary>
    private static readonly Palette Plain = new(
        Void: Color.FromRgb(0x14, 0x16, 0x1A),
        Navy: Color.FromRgb(0x1E, 0x21, 0x26),
        NavyLight: Color.FromRgb(0x34, 0x38, 0x40),
        CometBlue: Color.FromRgb(0x4A, 0x8C, 0xFF),
        Terracotta: Color.FromRgb(0x3A, 0x7B, 0xF0),
        FlameOrange: Color.FromRgb(0x6E, 0xA4, 0xFF),
        Sun: Color.FromRgb(0xF2, 0xF3, 0xF5),
        StarWhite: Color.FromRgb(0xF2, 0xF3, 0xF5),
        Dust: Color.FromRgb(0x9C, 0xA3, 0xAE));

    private static Palette P => Minimal ? Plain : Space;

    public static Color Void => P.Void;
    public static Color Navy => P.Navy;
    public static Color NavyLight => P.NavyLight;
    public static Color CometBlue => P.CometBlue;
    public static Color Terracotta => P.Terracotta;
    public static Color FlameOrange => P.FlameOrange;
    public static Color Sun => P.Sun;
    public static Color StarWhite => P.StarWhite;
    public static Color Dust => P.Dust;
    public static readonly Color RecordRed = Color.FromRgb(0xE5, 0x48, 0x4D);

    /// <summary>The neon outline of the comet (Minimal mode tray icon and panel mark).</summary>
    public static readonly Color Neon = Color.FromRgb(0x2E, 0xE6, 0xFF);

    public static SolidColorBrush VoidBrush => P.VoidBrush;
    public static SolidColorBrush NavyBrush => P.NavyBrush;
    public static SolidColorBrush NavyLightBrush => P.NavyLightBrush;
    public static SolidColorBrush CometBlueBrush => P.CometBlueBrush;
    public static SolidColorBrush TerracottaBrush => P.TerracottaBrush;
    public static SolidColorBrush SunBrush => P.SunBrush;
    public static SolidColorBrush StarWhiteBrush => P.StarWhiteBrush;
    public static SolidColorBrush DustBrush => P.DustBrush;

    public static LinearGradientBrush NebulaBrush => P.Nebula;

    private static readonly FontFamily SpaceDisplay = new(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Bungee Shade, Microsoft YaHei UI, Nirmala UI, Segoe UI");
    private static readonly FontFamily SpaceHeading = new(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Bungee, Microsoft YaHei UI, Nirmala UI, Segoe UI");
    private static readonly FontFamily PlainHeading = new("Segoe UI Semibold, Segoe UI Variable Display, Segoe UI");

    /// <summary>H1 / display font, 28 px or larger only. Chinese and Hindi fall back to Windows fonts.</summary>
    public static FontFamily DisplayFont => Minimal ? PlainHeading : SpaceDisplay;

    /// <summary>H2 / H3 font.</summary>
    public static FontFamily HeadingFont => Minimal ? PlainHeading : SpaceHeading;

    /// <summary>UI text: native Windows 11 font, falling back to Segoe UI on Windows 10.</summary>
    public static readonly FontFamily UiFont = new("Segoe UI Variable Text, Segoe UI");

    public static SolidColorBrush WithAlpha(Color c, byte alpha) => Frozen(Color.FromArgb(alpha, c.R, c.G, c.B));

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private sealed record Palette(Color Void, Color Navy, Color NavyLight, Color CometBlue, Color Terracotta, Color FlameOrange, Color Sun, Color StarWhite, Color Dust)
    {
        public SolidColorBrush VoidBrush { get; } = Frozen(Void);
        public SolidColorBrush NavyBrush { get; } = Frozen(Navy);
        public SolidColorBrush NavyLightBrush { get; } = Frozen(NavyLight);
        public SolidColorBrush CometBlueBrush { get; } = Frozen(CometBlue);
        public SolidColorBrush TerracottaBrush { get; } = Frozen(Terracotta);
        public SolidColorBrush SunBrush { get; } = Frozen(Sun);
        public SolidColorBrush StarWhiteBrush { get; } = Frozen(StarWhite);
        public SolidColorBrush DustBrush { get; } = Frozen(Dust);
        public LinearGradientBrush Nebula { get; } = FrozenGradient(Navy, Void);

        private static LinearGradientBrush FrozenGradient(Color top, Color bottom)
        {
            var b = new LinearGradientBrush(top, bottom, 90);
            b.Freeze();
            return b;
        }
    }
}
