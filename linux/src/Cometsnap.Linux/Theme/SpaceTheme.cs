using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Cometsnap.Linux.Theme;

/// <summary>
/// The "Electric" brand palette (see assets/BRAND.md).
/// Blue is for the tool (selection, focus); fire colors are for the brand (primary buttons, celebrations).
/// </summary>
public static class SpaceTheme
{
    /// <summary>
    /// Minimal mode: a neutral graphite palette and plain fonts instead of the space look.
    /// Windows built after a switch pick up the new colors.
    /// </summary>
    public static bool Minimal { get; set; }

    private static readonly Palette Space = new(
        Color.FromRgb(0x07, 0x11, 0x3A),   // void: night
        Color.FromRgb(0x0F, 0x1D, 0x57),   // navy: surface
        Color.FromRgb(0x22, 0x34, 0x8A),   // navy light: line
        Color.FromRgb(0x3D, 0x6B, 0xFF),   // comet blue: UI accent
        Color.FromRgb(0xE2, 0x55, 0x3A),   // terracotta: primary buttons
        Color.FromRgb(0xF0, 0x96, 0x25),   // flame orange
        Color.FromRgb(0xFF, 0xD6, 0x0A),   // sun: size tag, celebrations
        Color.FromRgb(0xFF, 0xFF, 0xFF),   // star white: text
        Color.FromRgb(0xA9, 0xB6, 0xF0),   // dust: muted text
        Color.FromRgb(0x1A, 0x2A, 0x70));  // hover

    /// <summary>Minimal mode: graphite surfaces, one calm blue accent, plain white text.</summary>
    private static readonly Palette Plain = new(
        Color.FromRgb(0x14, 0x16, 0x1A),
        Color.FromRgb(0x1E, 0x21, 0x26),
        Color.FromRgb(0x34, 0x38, 0x40),
        Color.FromRgb(0x4A, 0x8C, 0xFF),
        Color.FromRgb(0x3A, 0x7B, 0xF0),
        Color.FromRgb(0x6E, 0xA4, 0xFF),
        Color.FromRgb(0xF2, 0xF3, 0xF5),
        Color.FromRgb(0xF2, 0xF3, 0xF5),
        Color.FromRgb(0x9C, 0xA3, 0xAE),
        Color.FromRgb(0x2A, 0x2E, 0x35));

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

    public static IImmutableSolidColorBrush VoidBrush => P.VoidBrush;
    public static IImmutableSolidColorBrush NavyBrush => P.NavyBrush;
    public static IImmutableSolidColorBrush NavyLightBrush => P.NavyLightBrush;
    public static IImmutableSolidColorBrush CometBlueBrush => P.CometBlueBrush;
    public static IImmutableSolidColorBrush TerracottaBrush => P.TerracottaBrush;
    public static IImmutableSolidColorBrush SunBrush => P.SunBrush;
    public static IImmutableSolidColorBrush StarWhiteBrush => P.StarWhiteBrush;
    public static IImmutableSolidColorBrush DustBrush => P.DustBrush;
    public static readonly IImmutableSolidColorBrush RecordRedBrush = new ImmutableSolidColorBrush(RecordRed);
    public static IImmutableSolidColorBrush HoverBrush => P.HoverBrush;

    public static IBrush NebulaBrush => P.Nebula;

    private sealed class Palette
    {
        public Palette(Color @void, Color navy, Color navyLight, Color cometBlue, Color terracotta, Color flameOrange, Color sun, Color starWhite, Color dust, Color hover)
        {
            Void = @void; Navy = navy; NavyLight = navyLight; CometBlue = cometBlue; Terracotta = terracotta;
            FlameOrange = flameOrange; Sun = sun; StarWhite = starWhite; Dust = dust;
            VoidBrush = new ImmutableSolidColorBrush(@void);
            NavyBrush = new ImmutableSolidColorBrush(navy);
            NavyLightBrush = new ImmutableSolidColorBrush(navyLight);
            CometBlueBrush = new ImmutableSolidColorBrush(cometBlue);
            TerracottaBrush = new ImmutableSolidColorBrush(terracotta);
            SunBrush = new ImmutableSolidColorBrush(sun);
            StarWhiteBrush = new ImmutableSolidColorBrush(starWhite);
            DustBrush = new ImmutableSolidColorBrush(dust);
            HoverBrush = new ImmutableSolidColorBrush(hover);
            Nebula = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(navy, 0), new GradientStop(@void, 1) },
            }.ToImmutable();
        }

        public Color Void { get; }
        public Color Navy { get; }
        public Color NavyLight { get; }
        public Color CometBlue { get; }
        public Color Terracotta { get; }
        public Color FlameOrange { get; }
        public Color Sun { get; }
        public Color StarWhite { get; }
        public Color Dust { get; }
        public IImmutableSolidColorBrush VoidBrush { get; }
        public IImmutableSolidColorBrush NavyBrush { get; }
        public IImmutableSolidColorBrush NavyLightBrush { get; }
        public IImmutableSolidColorBrush CometBlueBrush { get; }
        public IImmutableSolidColorBrush TerracottaBrush { get; }
        public IImmutableSolidColorBrush SunBrush { get; }
        public IImmutableSolidColorBrush StarWhiteBrush { get; }
        public IImmutableSolidColorBrush DustBrush { get; }
        public IImmutableSolidColorBrush HoverBrush { get; }
        public IBrush Nebula { get; }
    }

    /// <summary>H1 / display font, 28 px or larger only.</summary>
    public static FontFamily DisplayFont => Minimal ? UiFont : SpaceDisplay;
    private static readonly FontFamily SpaceDisplay = new("avares://cometsnap/Assets/Fonts#Bungee Shade");

    /// <summary>H2 / H3 font.</summary>
    public static FontFamily HeadingFont => Minimal ? UiFont : SpaceHeading;
    private static readonly FontFamily SpaceHeading = new("avares://cometsnap/Assets/Fonts#Bungee");

    /// <summary>UI text: the desktop's own sans-serif fonts.</summary>
    public static readonly FontFamily UiFont = new("Inter, Cantarell, Ubuntu, Noto Sans, DejaVu Sans, Liberation Sans, sans-serif");

    public static IImmutableSolidColorBrush WithAlpha(Color c, byte alpha) => new ImmutableSolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));

    private static Bitmap? _logo;
    public static Bitmap Logo => _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://cometsnap/Assets/cometsnap-256.png")));

    public static Bitmap LoadAsset(string name) => new(AssetLoader.Open(new Uri($"avares://cometsnap/Assets/{name}")));
}
