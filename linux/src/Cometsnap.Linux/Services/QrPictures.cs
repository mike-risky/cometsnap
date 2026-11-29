using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Cometsnap.Core.QrCodes;
using Cometsnap.Core.Styling;
using Cometsnap.Linux.Core;

namespace Cometsnap.Linux.Services;

/// <summary>
/// Avalonia side of the QR code maker: logos as pixels (built-in icons, the Cometsnap logo, a
/// picture file), the frame caption drawn with the system font, PNG bytes. UI thread only.
/// </summary>
public static class QrPictures
{
    public const string CaptionFont = "Inter, DejaVu Sans, Noto Sans, sans-serif";
    private static readonly Dictionary<string, QrLogoPixels> _cache = new();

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
                    return Cached("cometsnap", () => FromBitmap(new Bitmap(AssetLoader.Open(new Uri("avares://cometsnap/Assets/cometsnap-512.png")))));
                case "file":
                    if (!File.Exists(d.LogoFile)) return null;
                    var key = "file:" + d.LogoFile + ":" + File.GetLastWriteTimeUtc(d.LogoFile).Ticks;
                    return Cached(key, () =>
                    {
                        using var bmp = new Bitmap(d.LogoFile);
                        var longest = Math.Max(bmp.PixelSize.Width, bmp.PixelSize.Height);
                        if (longest <= 1400) return FromBitmap(bmp);
                        var k = 1400.0 / longest;
                        using var small = bmp.CreateScaledBitmap(new PixelSize(Math.Max(1, (int)(bmp.PixelSize.Width * k)), Math.Max(1, (int)(bmp.PixelSize.Height * k))));
                        return FromBitmap(small);
                    });
            }
        }
        catch (Exception ex)
        {
            Log.Error("QR logo failed", ex);
        }
        return null;
    }

    public static QrArt.SvgLogo? SvgLogo(QrDesign design)
    {
        var d = design.Normalized();
        if (d.LogoKind == "icon" && QrIcons.Find(d.LogoIcon) is { } icon) return new QrArt.SvgLogo(icon.Path, null, 24, 24);
        if (Logo(d) is not { } pixels) return null;
        var svg = QrArt.LogoForSvg(d, pixels);
        using var bmp = ToBitmap(new StyledPixels(svg.Width, svg.Height, svg.Bgra));
        return new QrArt.SvgLogo(null, Convert.ToBase64String(CaptureStore.EncodePng(bmp)), svg.Width, svg.Height);
    }

    private static QrLogoPixels Cached(string key, Func<QrLogoPixels> make)
    {
        if (_cache.TryGetValue(key, out var hit)) return hit;
        if (_cache.Count > 24) _cache.Clear();
        return _cache[key] = make();
    }

    private static QrLogoPixels Icon(string path)
    {
        const int size = 512;
        using var rtb = new RenderTargetBitmap(new PixelSize(size, size));
        using (var ctx = rtb.CreateDrawingContext())
        using (ctx.PushTransform(Matrix.CreateScale(size / 24.0, size / 24.0)))
            ctx.DrawGeometry(Brushes.Black, null, Geometry.Parse("F1 " + path));
        return Read(rtb);
    }

    /// <summary>Any bitmap, drawn on a known pixel format and read back as straight-alpha BGRA.</summary>
    public static QrLogoPixels FromBitmap(Bitmap src)
    {
        using var rtb = new RenderTargetBitmap(src.PixelSize);
        using (var ctx = rtb.CreateDrawingContext())
            ctx.DrawImage(src, new Rect(0, 0, src.PixelSize.Width, src.PixelSize.Height));
        return Read(rtb);
    }

    private static unsafe QrLogoPixels Read(RenderTargetBitmap rtb)
    {
        var w = rtb.PixelSize.Width;
        var h = rtb.PixelSize.Height;
        var px = new byte[w * h * 4];
        fixed (byte* p = px)
            rtb.CopyPixels(new Avalonia.PixelRect(0, 0, w, h), (IntPtr)p, px.Length, w * 4);
        // premultiplied -> straight
        for (var i = 0; i < px.Length; i += 4)
        {
            var a = px[i + 3];
            if (a is 0 or 255) continue;
            px[i] = (byte)Math.Min(255, px[i] * 255 / a);
            px[i + 1] = (byte)Math.Min(255, px[i + 1] * 255 / a);
            px[i + 2] = (byte)Math.Min(255, px[i + 2] * 255 / a);
        }
        return new QrLogoPixels(px, w, h);
    }

    public static unsafe Bitmap ToBitmap(StyledPixels styled)
    {
        var px = (byte[])styled.Bgra.Clone();
        for (var i = 0; i < px.Length; i += 4)
        {
            var a = px[i + 3];
            if (a == 255) continue;
            px[i] = (byte)(px[i] * a / 255);
            px[i + 1] = (byte)(px[i + 1] * a / 255);
            px[i + 2] = (byte)(px[i + 2] * a / 255);
        }
        fixed (byte* p = px)
            return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, (IntPtr)p, new PixelSize(styled.Width, styled.Height), new Vector(96, 96), styled.Stride);
    }

    /// <summary>The finished picture: the code plus the caption text.</summary>
    public static Bitmap Finish(StyledPixels pixels, QrArt.Layout layout, QrDesign design)
    {
        var bmp = ToBitmap(pixels);
        var d = design.Normalized();
        if (!d.HasFrame || d.FrameText.Length == 0) return bmp;
        var rtb = new RenderTargetBitmap(new PixelSize(pixels.Width, pixels.Height));
        using (var ctx = rtb.CreateDrawingContext())
        {
            ctx.DrawImage(bmp, new Rect(0, 0, pixels.Width, pixels.Height));
            var m = layout.Module;
            var c = layout.Caption;
            var text = Text(d.FrameText, QrArt.FitFont(layout, d.FrameText) * m, d.FrameTextColor);
            var room = c.W * m * 0.9;
            if (text.Width > room) text = Text(d.FrameText, text.Height > 0 ? QrArt.FitFont(layout, d.FrameText) * m * room / text.Width : 1, d.FrameTextColor);
            ctx.DrawText(text, new Point(c.CX * m - text.Width / 2, c.CY * m - text.Height / 2));
        }
        bmp.Dispose();
        return rtb;
    }

    private static FormattedText Text(string s, double size, string color)
    {
        var rgb = StyleColors.Parse(color, 0xFFFFFF);
        return new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(CaptionFont), FontStyle.Normal, FontWeight.Bold), Math.Max(1, size),
            new ImmutableSolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)));
    }

    /// <summary>Straight BGRA of a finished picture, for the scan check.</summary>
    public static QrLogoPixels Pixels(Bitmap image) => FromBitmap(image);
}
