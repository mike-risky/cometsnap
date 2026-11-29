using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.QrCodes;
using Cometsnap.Core.Styling;

namespace Cometsnap.App.Services;

/// <summary>
/// WPF side of the QR code maker: logos as pixels (built-in icons, the Cometsnap logo, a picture
/// file), the frame caption drawn with the system font, PNG and SVG files. UI thread only (WPF
/// drawing), except <see cref="Render"/>'s pure part which <see cref="QrArt"/> does.
/// </summary>
public static class QrPictures
{
    public const string CaptionFont = "Segoe UI";
    private static readonly Dictionary<string, QrLogoPixels> _cache = new();

    /// <summary>The logo the design asks for, or null (none, or the picture can't be read).</summary>
    public static QrLogoPixels? Logo(QrDesign design)
    {
        var d = design.Normalized();
        try
        {
            switch (d.LogoKind)
            {
                case "icon":
                    return Cached("icon:" + d.LogoIcon, () => Icon(QrIcons.Find(d.LogoIcon)!.Path));
                case "cometsnap":
                    return Cached("cometsnap", () => FromBitmap(new BitmapImage(new Uri("pack://application:,,,/Assets/cometsnap-512.png"))));
                case "file":
                    if (!File.Exists(d.LogoFile)) return null;
                    var key = "file:" + d.LogoFile + ":" + File.GetLastWriteTimeUtc(d.LogoFile).Ticks;
                    return Cached(key, () => FromFile(d.LogoFile));
            }
        }
        catch (Exception ex)
        {
            Log.Error("QR logo failed", ex);
        }
        return null;
    }

    /// <summary>What the SVG gets for the middle: an icon's path, or the picture as PNG.</summary>
    public static QrArt.SvgLogo? SvgLogo(QrDesign design)
    {
        var d = design.Normalized();
        if (d.LogoKind == "icon" && QrIcons.Find(d.LogoIcon) is { } icon) return new QrArt.SvgLogo(icon.Path, null, 24, 24);
        if (Logo(d) is not { } pixels) return null;
        var svg = QrArt.LogoForSvg(d, pixels);
        return new QrArt.SvgLogo(null, Convert.ToBase64String(Png(ToBitmap(new StyledPixels(svg.Width, svg.Height, svg.Bgra)))), svg.Width, svg.Height);
    }

    private static QrLogoPixels Cached(string key, Func<QrLogoPixels> make)
    {
        if (_cache.TryGetValue(key, out var hit)) return hit;
        if (_cache.Count > 24) _cache.Clear();
        return _cache[key] = make();
    }

    /// <summary>A built-in icon (24 x 24 path) drawn black on see-through, 512 px.</summary>
    private static QrLogoPixels Icon(string path)
    {
        const int size = 512;
        var geometry = Geometry.Parse("F1 " + path);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 24.0, size / 24.0));
            dc.DrawGeometry(Brushes.Black, null, geometry);
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        return FromBitmap(bmp);
    }

    private static QrLogoPixels FromFile(string path)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        img.UriSource = new Uri(path);
        img.EndInit();
        // Huge photos are shrunk: the logo is at most a third of the code.
        BitmapSource src = img;
        var longest = Math.Max(img.PixelWidth, img.PixelHeight);
        if (longest > 1400) src = new TransformedBitmap(img, new ScaleTransform(1400.0 / longest, 1400.0 / longest));
        return FromBitmap(src);
    }

    /// <summary>Straight-alpha BGRA pixels of any bitmap.</summary>
    public static QrLogoPixels FromBitmap(BitmapSource src)
    {
        var conv = src.Format == PixelFormats.Bgra32 ? src : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        var w = conv.PixelWidth;
        var h = conv.PixelHeight;
        var px = new byte[w * h * 4];
        conv.CopyPixels(px, w * 4, 0);
        return new QrLogoPixels(px, w, h);
    }

    public static BitmapSource ToBitmap(StyledPixels p)
    {
        var bmp = BitmapSource.Create(p.Width, p.Height, 96, 96, PixelFormats.Bgra32, null, p.Bgra, p.Stride);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>The finished picture: the code from <see cref="QrArt.Render"/> plus the caption text.</summary>
    public static BitmapSource Finish(StyledPixels pixels, QrArt.Layout layout, QrDesign design)
    {
        var bmp = ToBitmap(pixels);
        var d = design.Normalized();
        if (!d.HasFrame || d.FrameText.Length == 0) return bmp;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(bmp, new Rect(0, 0, pixels.Width, pixels.Height));
            var m = layout.Module;
            var c = layout.Caption;
            var size = QrArt.FitFont(layout, d.FrameText) * m;
            var text = Text(d.FrameText, size, d.FrameTextColor);
            // Real fonts differ from the estimate: shrink until it truly fits.
            var room = c.W * m * 0.9;
            if (text.Width > room) text = Text(d.FrameText, size * room / text.Width, d.FrameTextColor);
            dc.DrawText(text, new Point(c.CX * m - text.Width / 2, c.CY * m - text.Height / 2));
        }
        var rt = new RenderTargetBitmap(pixels.Width, pixels.Height, 96, 96, PixelFormats.Pbgra32);
        rt.Render(visual);
        var straight = new FormatConvertedBitmap(rt, PixelFormats.Bgra32, null, 0);
        straight.Freeze();
        return straight;
    }

    private static FormattedText Text(string s, double size, string color) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(CaptionFont), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            Math.Max(1, size), new SolidColorBrush(ToColor(StyleColors.Parse(color, 0xFFFFFF))), 1.0);

    private static Color ToColor(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static byte[] Png(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Straight BGRA of a finished picture, for the scan check.</summary>
    public static (byte[] Bgra, int W, int H) Pixels(BitmapSource image)
    {
        var p = FromBitmap(image);
        return (p.Bgra, p.Width, p.Height);
    }
}
