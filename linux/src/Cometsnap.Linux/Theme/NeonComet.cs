using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Cometsnap.Linux.Core;

namespace Cometsnap.Linux.Theme;

/// <summary>
/// Minimal mode's logo: the comet as a thin neon outline (a round rock and its cone of a tail),
/// drawn in 64×64 coordinates. Used for the tray icon and the tiny mark at the bottom of the panel.
/// </summary>
public static class NeonComet
{
    // Rock: center (24, 40), radius 12. Tail tip: (56, 8). The tail's two sides touch the rock.
    private static readonly Geometry Outline = Geometry.Parse("M 18.07,29.57 L 56,8 L 34.43,45.93 A 12,12 0 1 1 18.07,29.57 Z");
    private static readonly Geometry Crater = Geometry.Parse("M 25.5,40 A 3.5,3.5 0 1 1 18.5,40 A 3.5,3.5 0 1 1 25.5,40 Z");

    private static readonly Dictionary<int, Bitmap> Cache = new();

    /// <summary>The outline, with a soft glow, as a square bitmap. Thicker lines for small sizes.</summary>
    public static Bitmap Bitmap(int size)
    {
        if (Cache.TryGetValue(size, out var cached)) return cached;
        var line = Math.Max(4.5, 96.0 / size);
        var rtb = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        try
        {
            using var dc = rtb.CreateDrawingContext();
            using var _ = dc.PushTransform(Matrix.CreateScale(size / 64.0, size / 64.0));
            var neon = SpaceTheme.Neon;
            var glow = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(0x50, neon.R, neon.G, neon.B)), line * 2.4, lineJoin: PenLineJoin.Round);
            var core = new ImmutablePen(new ImmutableSolidColorBrush(neon), line, lineJoin: PenLineJoin.Round);
            dc.DrawGeometry(null, glow, Outline);
            dc.DrawGeometry(null, core, Outline);
            // At tray size the crater would only be a blur.
            if (size >= 24) dc.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(neon), line * 0.6), Crater);
        }
        catch (Exception ex)
        {
            Log.Error("Could not draw the neon comet", ex);
        }
        return Cache[size] = rtb;
    }
}
