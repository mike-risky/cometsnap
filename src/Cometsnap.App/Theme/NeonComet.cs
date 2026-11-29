using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cometsnap.App.Recording;
using Cometsnap.Core.Diagnostics;

namespace Cometsnap.App.Theme;

/// <summary>
/// Minimal mode's logo: the comet as a thin neon outline (a round rock and its cone of a tail),
/// drawn in 64×64 coordinates. Used for the tray icon and the tiny mark at the bottom of the panel.
/// </summary>
public static class NeonComet
{
    // Rock: center (24, 40), radius 12. Tail tip: (56, 8). The tail's two sides touch the rock.
    private const string Outline = "M 18.07,29.57 L 56,8 L 34.43,45.93 A 12,12 0 1 1 18.07,29.57 Z";
    private const string Crater = "M 25.5,40 A 3.5,3.5 0 1 1 18.5,40 A 3.5,3.5 0 1 1 25.5,40 Z";

    /// <summary>The outline with a soft glow. Thicker lines for the tiny tray icon.</summary>
    public static DrawingGroup Drawing(double line = 4.5, bool crater = true)
    {
        var shape = Geometry.Parse(Outline);
        shape.Freeze();
        var g = new DrawingGroup();
        var glow = new Pen(SpaceTheme.WithAlpha(SpaceTheme.Neon, 0x50), line * 2.4) { LineJoin = PenLineJoin.Round };
        var core = new Pen(new SolidColorBrush(SpaceTheme.Neon), line) { LineJoin = PenLineJoin.Round };
        glow.Freeze();
        core.Freeze();
        g.Children.Add(new GeometryDrawing(null, glow, shape));
        g.Children.Add(new GeometryDrawing(null, core, shape));
        if (crater)
        {
            var dot = Geometry.Parse(Crater);
            dot.Freeze();
            g.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(SpaceTheme.Neon), line * 0.6), dot));
        }
        // Keep the whole 64×64 box, so the mark sits where the logo did.
        g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 64, 64))));
        g.Freeze();
        return g;
    }

    /// <summary>The mark as an image, for the panel.</summary>
    public static ImageSource Image()
    {
        var image = new DrawingImage(Drawing());
        image.Freeze();
        return image;
    }

    /// <summary>A tray icon of the neon outline. Zero on failure (the normal icon stays).</summary>
    public static IntPtr CreateTrayIcon(int size)
    {
        try
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(size / 64.0, size / 64.0));
                // At 16 px a line must stay about 1.5 px wide to read; the crater would be a blur.
                dc.DrawDrawing(Drawing(line: Math.Max(4.5, 96.0 / size), crater: size >= 24));
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var straight = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[size * size * 4];
            straight.CopyPixels(pixels, size * 4, 0);
            return RecordingIcons.CreateIcon(pixels, size);
        }
        catch (Exception ex)
        {
            Log.Error("Could not build the neon tray icon", ex);
            return IntPtr.Zero;
        }
    }
}
