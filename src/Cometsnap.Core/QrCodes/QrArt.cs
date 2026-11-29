using System.Globalization;
using System.Text;
using Cometsnap.Core.Styling;

namespace Cometsnap.Core.QrCodes;

/// <summary>A picture for the middle of a code: 32-bit BGRA, straight (not premultiplied) alpha, rows of Width * 4 bytes.</summary>
public sealed record QrLogoPixels(byte[] Bgra, int Width, int Height);

/// <summary>
/// Draws a QR code in a <see cref="QrDesign"/>, as pixels (PNG, clipboard, preview) or as SVG.
/// Plain code with no UI framework, shared by Windows and Linux; the Mac has a line-by-line Swift
/// port. Every shape is described once in "square" units and either tested point by point
/// (pixels, 4 x 4 samples for smooth edges) or written as an SVG path, so both outputs match.
/// The caption text of a frame is the one thing drawn by the app (it needs the system fonts):
/// <see cref="Layout.Caption"/> says where.
/// </summary>
public static class QrArt
{
    /// <summary>Where everything sits, in squares ("modules") of the code. Multiply by <see cref="Module"/> for pixels.</summary>
    public sealed record Layout(
        double Width, double Height, double Module,
        double TileX, double TileY, double Tile, double TileRadius,
        double CodeX, double CodeY, int Count,
        Rect Caption, double CaptionFontSize)
    {
        public int PixelWidth => (int)Math.Round(Width * Module);
        public int PixelHeight => (int)Math.Round(Height * Module);
    }

    public readonly record struct Rect(double X, double Y, double W, double H)
    {
        public bool IsEmpty => W <= 0 || H <= 0;
        public double CX => X + W / 2;
        public double CY => Y + H / 2;
    }

    /// <summary>Sizes in squares; <paramref name="width"/> is the width of the whole picture in pixels (1 for SVG units).</summary>
    public static Layout Measure(QrMatrix m, QrDesign design, double width)
    {
        var d = design.Normalized();
        var n = m.Size;
        var tile = n + 2.0 * d.QuietZone;
        var tileR = tile / 2 * d.BackgroundRadius / 100.0;
        var cap = Math.Max(4.0, tile * 0.17);
        double w = tile, h = tile, tx = 0, ty = 0;
        var caption = new Rect(0, 0, 0, 0);
        double font = 0;
        switch (d.FrameKind)
        {
            case "box":
            {
                var b = Math.Max(1.0, tile * 0.035);
                w = tile + 2 * b;
                h = tile + 2 * b + cap - b;
                tx = ty = b;
                caption = new Rect(b, b + tile, tile, cap - b);
                font = caption.H * 0.5;
                break;
            }
            case "banner":
                h = tile + cap;
                caption = new Rect(0, tile, tile, cap);
                font = cap * 0.42;
                break;
            case "pill":
            {
                var gap = cap * 0.25;
                var ph = cap * 0.85;
                var pw = tile * 0.72;
                h = tile + gap + ph;
                caption = new Rect((tile - pw) / 2, tile + gap, pw, ph);
                font = ph * 0.44;
                break;
            }
        }
        var module = width / w;
        return new Layout(w, h, module, tx, ty, tile, tileR, tx + d.QuietZone, ty + d.QuietZone, n, caption, font);
    }

    // ------------------------------------------------------------------ paints

    /// <summary>A solid color or a gradient over a box (in squares). Colors are 0xRRGGBB.</summary>
    private sealed class Paint
    {
        public uint C1, C2;
        public int Mode; // 0 solid, 1 linear, 2 radial
        public double X0, Y0, Dx, Dy, Len, Cx, Cy, Radius;

        public static Paint Solid(uint c) => new() { C1 = c, C2 = c };

        public static Paint Make(string mode, uint c1, uint c2, double angle, double x, double y, double w, double h)
        {
            var p = new Paint { C1 = c1, C2 = c2, Mode = mode == "linear" ? 1 : mode == "radial" ? 2 : 0 };
            if (c1 == c2) p.Mode = 0;
            var a = angle * Math.PI / 180;
            p.Dx = Math.Cos(a);
            p.Dy = Math.Sin(a);
            p.Cx = x + w / 2;
            p.Cy = y + h / 2;
            // Half the length of the gradient line: it just reaches the far corners of the box.
            p.Len = w / 2 * Math.Abs(p.Dx) + h / 2 * Math.Abs(p.Dy);
            p.X0 = p.Cx - p.Dx * p.Len;
            p.Y0 = p.Cy - p.Dy * p.Len;
            p.Radius = Math.Sqrt(w * w + h * h) / 2;
            return p;
        }

        public double T(double x, double y) => Mode switch
        {
            1 => Math.Clamp(((x - X0) * Dx + (y - Y0) * Dy) / (2 * Len), 0, 1),
            2 => Math.Clamp(Math.Sqrt((x - Cx) * (x - Cx) + (y - Cy) * (y - Cy)) / Radius, 0, 1),
            _ => 0,
        };

        public uint At(double x, double y)
        {
            if (Mode == 0) return C1;
            var t = T(x, y);
            static uint Mix(uint a, uint b, double t, int sh) =>
                (uint)Math.Round(((a >> sh) & 0xFF) * (1 - t) + ((b >> sh) & 0xFF) * t) << sh;
            return Mix(C1, C2, t, 16) | Mix(C1, C2, t, 8) | Mix(C1, C2, t, 0);
        }
    }

    /// <summary>All paints and shapes of one drawing, worked out once.</summary>
    private sealed class Scene
    {
        public required QrDesign D;
        public required QrMatrix M;
        public required Layout L;
        public required Paint Fill, FrameFill, BallFill, Back, Plate, FramePaint;
        public required bool[] Hidden; // squares under the logo
        public bool HasLogo;
        public Rect LogoBox;   // where the logo picture goes
        public Rect PlateBox;  // the plate behind it
        public double PlateRadius;
    }

    private static Scene Build(QrMatrix m, QrDesign design, double width, bool hasLogo)
    {
        var d = design.Normalized();
        var l = Measure(m, d, width);
        var c1 = StyleColors.Parse(d.Color, 0);
        var c2 = StyleColors.Parse(d.Color2, c1);
        var fill = Paint.Make(d.FillMode, c1, c2, d.GradientAngle, l.CodeX, l.CodeY, l.Count, l.Count);
        var back = Paint.Make(d.BackgroundMode == "gradient" ? "linear" : "solid", StyleColors.Parse(d.Background, 0xFFFFFF),
            StyleColors.Parse(d.Background2, 0xFFFFFF), 90, l.TileX, l.TileY, l.Tile, l.Tile);
        var s = new Scene
        {
            D = d, M = m, L = l, Fill = fill,
            FrameFill = d.CustomEyeColors ? Paint.Solid(StyleColors.Parse(d.EyeFrameColor, c1)) : fill,
            BallFill = d.CustomEyeColors ? Paint.Solid(StyleColors.Parse(d.EyeBallColor, c1)) : fill,
            Back = back,
            Plate = d.BackgroundMode == "gradient" ? back : Paint.Solid(StyleColors.Parse(d.Background, 0xFFFFFF)),
            FramePaint = Paint.Solid(StyleColors.Parse(d.FrameColor, 0)),
            Hidden = new bool[m.Size * m.Size],
            HasLogo = hasLogo && d.LogoKind != "none",
        };
        if (s.HasLogo)
        {
            var side = m.Size * d.LogoSize / 100.0;
            var cx = l.CodeX + m.Size / 2.0;
            var cy = l.CodeY + m.Size / 2.0;
            s.LogoBox = new Rect(cx - side / 2, cy - side / 2, side, side);
            var pad = d.LogoPlate == "none" ? 0 : side * d.LogoPadding / 100.0;
            if (d.LogoPlate == "circle") pad += side * 0.08; // the corners of a square logo stay inside the circle
            s.PlateBox = new Rect(cx - side / 2 - pad, cy - side / 2 - pad, side + 2 * pad, side + 2 * pad);
            s.PlateRadius = d.LogoPlate switch { "circle" => s.PlateBox.W / 2, "rounded" => s.PlateBox.W * 0.22, _ => 0 };
            if (d.ClearBehindLogo || d.LogoPlate != "none")
            {
                // A little air around the plate (or the logo itself when there is no plate).
                var clear = d.LogoPlate == "none" ? s.LogoBox : s.PlateBox;
                var air = 0.15;
                for (var y = 0; y < m.Size; y++)
                    for (var x = 0; x < m.Size; x++)
                    {
                        if (m.EyeAt(x, y) >= 0) continue;
                        double x0 = l.CodeX + x, y0 = l.CodeY + y;
                        bool hit;
                        if (d.LogoPlate == "circle")
                        {
                            var nx = Math.Clamp(clear.CX, x0, x0 + 1) - clear.CX;
                            var ny = Math.Clamp(clear.CY, y0, y0 + 1) - clear.CY;
                            hit = nx * nx + ny * ny < (clear.W / 2 + air) * (clear.W / 2 + air);
                        }
                        else
                        {
                            hit = x0 + 1 > clear.X - air && x0 < clear.X + clear.W + air && y0 + 1 > clear.Y - air && y0 < clear.Y + clear.H + air;
                        }
                        s.Hidden[y * m.Size + x] = hit;
                    }
            }
        }
        return s;
    }

    // ------------------------------------------------------------------ shapes

    /// <summary>Corner radii: top left, top right, bottom right, bottom left.</summary>
    private readonly record struct Radii(double TL, double TR, double BR, double BL)
    {
        public static Radii All(double r) => new(r, r, r, r);
    }

    private static bool InRoundRect(double x, double y, double rx, double ry, double w, double h, Radii r)
    {
        var lx = x - rx;
        var ly = y - ry;
        if (lx < 0 || ly < 0 || lx > w || ly > h) return false;
        static bool Corner(double dx, double dy, double rad) => dx * dx + dy * dy <= rad * rad;
        if (r.TL > 0 && lx < r.TL && ly < r.TL) return Corner(lx - r.TL, ly - r.TL, r.TL);
        if (r.TR > 0 && lx > w - r.TR && ly < r.TR) return Corner(lx - (w - r.TR), ly - r.TR, r.TR);
        if (r.BR > 0 && lx > w - r.BR && ly > h - r.BR) return Corner(lx - (w - r.BR), ly - (h - r.BR), r.BR);
        if (r.BL > 0 && lx < r.BL && ly > h - r.BL) return Corner(lx - r.BL, ly - (h - r.BL), r.BL);
        return true;
    }

    private static bool InPolygon(double x, double y, double[] pts, double ox, double oy, double scale)
    {
        var inside = false;
        var n = pts.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            double xi = ox + pts[2 * i] * scale, yi = oy + pts[2 * i + 1] * scale;
            double xj = ox + pts[2 * j] * scale, yj = oy + pts[2 * j + 1] * scale;
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }

    /// <summary>Shapes on a unit square (0..1), centered at 0.5.</summary>
    private static readonly double[] DiamondPts = [0.5, 0, 1, 0.5, 0.5, 1, 0, 0.5];
    private static readonly double[] SparklePts = [0.5, 0, 0.66, 0.34, 1, 0.5, 0.66, 0.66, 0.5, 1, 0.34, 0.66, 0, 0.5, 0.34, 0.34];
    private static readonly double[] OctagonPts = [0.3, 0, 0.7, 0, 1, 0.3, 1, 0.7, 0.7, 1, 0.3, 1, 0, 0.7, 0, 0.3];

    /// <summary>A dot's outline for the square at (x, y): where it is rounded depends on its dark neighbors.</summary>
    private readonly record struct DotShape(int Kind, double X, double Y, double W, double H, Radii R);
    // Kind: 0 round rect, 1 circle (in X,Y,W), 2 polygon diamond, 3 sparkle

    private static DotShape Dot(Scene s, int x, int y, string shape)
    {
        var ox = s.L.CodeX + x;
        var oy = s.L.CodeY + y;
        var k = s.D.DotScale / 100.0;
        var inset = (1 - k) / 2;
        bool N(int dx, int dy) => s.M[x + dx, y + dy] && !IsHidden(s, x + dx, y + dy) && !IsBall(s, x + dx, y + dy);
        switch (shape)
        {
            case "rounded":
                return new DotShape(0, ox + inset, oy + inset, k, k, Radii.All(0.32 * k));
            case "dots":
                return new DotShape(1, ox + inset, oy + inset, k, k, default);
            case "diamond":
                return new DotShape(2, ox + inset, oy + inset, k, k, default);
            case "stars":
                return new DotShape(3, ox + inset, oy + inset, k, k, default);
            case "fluid":
            {
                bool l = N(-1, 0), r = N(1, 0), t = N(0, -1), b = N(0, 1);
                return new DotShape(0, ox, oy, 1, 1, new Radii(!l && !t ? 0.5 : 0, !r && !t ? 0.5 : 0, !r && !b ? 0.5 : 0, !l && !b ? 0.5 : 0));
            }
            case "classy":
            {
                bool l = N(-1, 0), r = N(1, 0), t = N(0, -1), b = N(0, 1);
                return new DotShape(0, ox, oy, 1, 1, new Radii(!l && !t ? 0.5 : 0, 0, !r && !b ? 0.5 : 0, 0));
            }
            case "lines":
            {
                bool t = N(0, -1), b = N(0, 1);
                var lw = 0.78 * k;
                return new DotShape(0, ox + (1 - lw) / 2, oy, lw, 1, new Radii(t ? 0 : lw / 2, t ? 0 : lw / 2, b ? 0 : lw / 2, b ? 0 : lw / 2));
            }
            default:
                return new DotShape(0, ox + inset, oy + inset, k, k, default);
        }
    }

    private static bool IsHidden(Scene s, int x, int y) => x >= 0 && y >= 0 && x < s.M.Size && y < s.M.Size && s.Hidden[y * s.M.Size + x];

    private static bool IsBall(Scene s, int x, int y)
    {
        var e = s.M.EyeAt(x, y);
        if (e < 0) return false;
        var (ex, ey) = s.M.EyeOrigin(e);
        return x - ex is >= 2 and <= 4 && y - ey is >= 2 and <= 4;
    }

    /// <summary>Does this dark square get drawn as a dot? (Eyes have their own shapes, except the "dots" eye frame.)</summary>
    private static bool DrawsDot(Scene s, int x, int y)
    {
        if (!s.M[x, y] || s.Hidden[y * s.M.Size + x]) return false;
        if (s.M.EyeAt(x, y) < 0) return true;
        return s.D.EyeFrameShape == "dots" && !IsBall(s, x, y);
    }

    private static bool InDot(DotShape d, double x, double y) => d.Kind switch
    {
        1 => (x - d.X - d.W / 2) * (x - d.X - d.W / 2) + (y - d.Y - d.H / 2) * (y - d.Y - d.H / 2) <= d.W * d.W / 4,
        2 => InPolygon(x, y, DiamondPts, d.X, d.Y, d.W),
        3 => InPolygon(x, y, SparklePts, d.X, d.Y, d.W),
        _ => InRoundRect(x, y, d.X, d.Y, d.W, d.H, d.R),
    };

    /// <summary>An eye's outer frame (a ring) as an outer and an inner shape, for eye 0, 1 or 2.</summary>
    private static (int Kind, Radii Outer, Radii Inner) EyeFrame(string shape, int eye)
    {
        Radii Leaf(double r) => eye == 0 ? new Radii(r, 0, r, 0) : new Radii(0, r, 0, r);
        return shape switch
        {
            "rounded" => (0, Radii.All(1.6), Radii.All(0.9)),
            "soft" => (0, Radii.All(2.8), Radii.All(1.9)),
            "circle" => (1, default, default),
            "leaf" => (0, Leaf(3.0), Leaf(2.0)),
            _ => (0, default, default),
        };
    }

    private static bool InEyeFrame(Scene s, int eye, double x, double y)
    {
        var (ex, ey) = s.M.EyeOrigin(eye);
        double ox = s.L.CodeX + ex, oy = s.L.CodeY + ey;
        var (kind, outer, inner) = EyeFrame(s.D.EyeFrameShape, eye);
        if (kind == 1)
        {
            var dx = x - ox - 3.5;
            var dy = y - oy - 3.5;
            var dd = dx * dx + dy * dy;
            return dd <= 3.5 * 3.5 && dd >= 2.5 * 2.5;
        }
        return InRoundRect(x, y, ox, oy, 7, 7, outer) && !InRoundRect(x, y, ox + 1, oy + 1, 5, 5, inner);
    }

    private static bool InEyeBall(Scene s, int eye, double x, double y)
    {
        var (ex, ey) = s.M.EyeOrigin(eye);
        double ox = s.L.CodeX + ex + 2, oy = s.L.CodeY + ey + 2;
        Radii Leaf(double r) => eye == 0 ? new Radii(r, 0, r, 0) : new Radii(0, r, 0, r);
        return s.D.EyeBallShape switch
        {
            "rounded" => InRoundRect(x, y, ox, oy, 3, 3, Radii.All(0.8)),
            "circle" => (x - ox - 1.5) * (x - ox - 1.5) + (y - oy - 1.5) * (y - oy - 1.5) <= 1.5 * 1.5,
            "leaf" => InRoundRect(x, y, ox, oy, 3, 3, Leaf(1.5)),
            "diamond" => InPolygon(x, y, DiamondPts, ox - 0.35, oy - 0.35, 3.7),
            "octagon" => InPolygon(x, y, OctagonPts, ox, oy, 3),
            _ => InRoundRect(x, y, ox, oy, 3, 3, default),
        };
    }

    private static bool InPlate(Scene s, double x, double y)
    {
        var p = s.PlateBox;
        return s.D.LogoPlate == "circle"
            ? (x - p.CX) * (x - p.CX) + (y - p.CY) * (y - p.CY) <= p.W * p.W / 4
            : InRoundRect(x, y, p.X, p.Y, p.W, p.H, Radii.All(s.PlateRadius));
    }

    /// <summary>The frame's own shapes (behind the code): its color, or nothing.</summary>
    private static bool InFrame(Scene s, double x, double y)
    {
        var l = s.L;
        switch (s.D.FrameKind)
        {
            case "box":
                return InRoundRect(x, y, 0, 0, l.Width, l.Height, Radii.All(l.TileRadius + l.TileX));
            case "banner":
            {
                var r = l.TileRadius;
                return InRoundRect(x, y, 0, l.Tile - Math.Max(r, 0.5), l.Tile, l.Height - l.Tile + Math.Max(r, 0.5), new Radii(0, 0, Math.Max(r, l.Caption.H * 0.18), Math.Max(r, l.Caption.H * 0.18)));
            }
            case "pill":
                return InRoundRect(x, y, l.Caption.X, l.Caption.Y, l.Caption.W, l.Caption.H, Radii.All(l.Caption.H / 2));
        }
        return false;
    }

    /// <summary>The color at one point (in squares) as 0xAARRGGBB; 0 = nothing (see-through).</summary>
    private static uint Sample(Scene s, double x, double y)
    {
        var l = s.L;
        // logo plate, on top of everything but the logo
        if (s.HasLogo && s.D.LogoPlate != "none" && InPlate(s, x, y)) return 0xFF000000 | s.Plate.At(x, y);

        var cx = (int)Math.Floor(x - l.CodeX);
        var cy = (int)Math.Floor(y - l.CodeY);
        var n = s.M.Size;
        if (cx >= 0 && cy >= 0 && cx < n && cy < n)
        {
            var eye = s.M.EyeAt(cx, cy);
            if (eye >= 0)
            {
                if (InEyeBall(s, eye, x, y)) return 0xFF000000 | s.BallFill.At(x, y);
                if (s.D.EyeFrameShape != "dots" && InEyeFrame(s, eye, x, y)) return 0xFF000000 | s.FrameFill.At(x, y);
            }
            if (DrawsDot(s, cx, cy) && InDot(Dot(s, cx, cy, s.D.DotShape), x, y))
                return 0xFF000000 | (eye >= 0 ? s.FrameFill : s.Fill).At(x, y);
        }

        if (s.D.BackgroundMode != "none" && InRoundRect(x, y, l.TileX, l.TileY, l.Tile, l.Tile, Radii.All(l.TileRadius)))
            return 0xFF000000 | s.Back.At(x, y);
        if (s.D.FrameKind != "none" && InFrame(s, x, y)) return 0xFF000000 | s.FramePaint.At(x, y);
        return 0;
    }

    // ------------------------------------------------------------------ pixels

    /// <summary>
    /// Draws the code <paramref name="width"/> pixels wide (the height follows the frame). Returns the
    /// pixels and the layout (in pixels: multiply the layout's squares by <c>Layout.Module</c>).
    /// </summary>
    public static (StyledPixels Pixels, Layout Layout) Render(QrMatrix m, QrDesign design, int width, QrLogoPixels? logo = null)
    {
        width = Math.Clamp(width, 64, 8192);
        var s = Build(m, design, width, logo is not null);
        var l = s.L;
        var pw = l.PixelWidth;
        var ph = l.PixelHeight;
        var dst = new byte[pw * ph * 4];
        var unit = 1 / l.Module;
        var k = l.Module >= 12 ? 3 : 4; // samples per side
        var weight = 1.0 / (k * k);

        Parallel.For(0, ph, py =>
        {
            for (var px = 0; px < pw; px++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (var sy = 0; sy < k; sy++)
                {
                    var y = (py + (sy + 0.5) / k) * unit;
                    for (var sx = 0; sx < k; sx++)
                    {
                        var x = (px + (sx + 0.5) / k) * unit;
                        var c = Sample(s, x, y);
                        if (c == 0) continue;
                        r += (c >> 16) & 0xFF;
                        g += (c >> 8) & 0xFF;
                        b += c & 0xFF;
                        a += 1;
                    }
                }
                if (a == 0) continue;
                var i = (py * pw + px) * 4;
                // straight alpha: average color of the covered samples
                dst[i] = (byte)Math.Round(b / a);
                dst[i + 1] = (byte)Math.Round(g / a);
                dst[i + 2] = (byte)Math.Round(r / a);
                dst[i + 3] = (byte)Math.Round(a * weight * 255);
            }
        });

        if (s.HasLogo && logo is not null) DrawLogo(s, dst, pw, ph, logo);
        return (new StyledPixels(pw, ph, dst), l);
    }

    /// <summary>The logo picture, fitted in its box (aspect kept), recolored as the design says, then laid on top.</summary>
    private static void DrawLogo(Scene s, byte[] dst, int pw, int ph, QrLogoPixels logo)
    {
        var mod = s.L.Module;
        var box = s.LogoBox;
        var (fx, fy, fw, fh) = Fit(logo.Width, logo.Height, box.X * mod, box.Y * mod, box.W * mod, box.H * mod);
        var tw = Math.Max(1, (int)Math.Round(fw));
        var th = Math.Max(1, (int)Math.Round(fh));
        var scaled = Resample(logo.Bgra, logo.Width, logo.Height, tw, th);
        var x0 = (int)Math.Round(fx);
        var y0 = (int)Math.Round(fy);
        var mode = s.D.LogoColorMode;
        var tint = StyleColors.Parse(s.D.LogoColor, 0);
        for (var y = 0; y < th; y++)
        {
            var dy = y0 + y;
            if (dy < 0 || dy >= ph) continue;
            for (var x = 0; x < tw; x++)
            {
                var dx = x0 + x;
                if (dx < 0 || dx >= pw) continue;
                var si = (y * tw + x) * 4;
                var sa = scaled[si + 3] / 255.0;
                if (sa <= 0) continue;
                double sb = scaled[si], sg = scaled[si + 1], sr = scaled[si + 2];
                if (mode != "original")
                {
                    var c = mode == "color" ? tint : s.Fill.At((dx + 0.5) / mod, (dy + 0.5) / mod);
                    sr = (c >> 16) & 0xFF; sg = (c >> 8) & 0xFF; sb = c & 0xFF;
                }
                var di = (dy * pw + dx) * 4;
                var da = dst[di + 3] / 255.0;
                var oa = sa + da * (1 - sa);
                if (oa <= 0) continue;
                dst[di] = (byte)Math.Round((sb * sa + dst[di] * da * (1 - sa)) / oa);
                dst[di + 1] = (byte)Math.Round((sg * sa + dst[di + 1] * da * (1 - sa)) / oa);
                dst[di + 2] = (byte)Math.Round((sr * sa + dst[di + 2] * da * (1 - sa)) / oa);
                dst[di + 3] = (byte)Math.Round(oa * 255);
            }
        }
    }

    /// <summary>
    /// The logo picture as it goes into an SVG: at most <paramref name="max"/> pixels, and white
    /// (shape kept) when the design recolors it, so it can serve as a mask.
    /// </summary>
    public static QrLogoPixels LogoForSvg(QrDesign design, QrLogoPixels logo, int max = 512)
    {
        var k = Math.Min(1.0, (double)max / Math.Max(logo.Width, logo.Height));
        var w = Math.Max(1, (int)Math.Round(logo.Width * k));
        var h = Math.Max(1, (int)Math.Round(logo.Height * k));
        var px = k < 1 ? Resample(logo.Bgra, logo.Width, logo.Height, w, h) : (byte[])logo.Bgra.Clone();
        if (design.Normalized().LogoColorMode != "original")
            for (var i = 0; i < px.Length; i += 4) px[i] = px[i + 1] = px[i + 2] = 255;
        return new QrLogoPixels(px, w, h);
    }

    /// <summary>A w x h picture fitted (aspect kept) and centered in a box.</summary>
    public static (double X, double Y, double W, double H) Fit(int w, int h, double bx, double by, double bw, double bh)
    {
        var k = Math.Min(bw / Math.Max(1, w), bh / Math.Max(1, h));
        var fw = w * k;
        var fh = h * k;
        return (bx + (bw - fw) / 2, by + (bh - fh) / 2, fw, fh);
    }

    /// <summary>Resizes straight-alpha BGRA: averages areas when shrinking, bilinear when growing.</summary>
    public static byte[] Resample(byte[] src, int sw, int sh, int tw, int th)
    {
        var dst = new byte[tw * th * 4];
        var kx = (double)sw / tw;
        var ky = (double)sh / th;
        for (var y = 0; y < th; y++)
            for (var x = 0; x < tw; x++)
            {
                double r = 0, g = 0, b = 0, a = 0, wsum = 0;
                if (kx > 1 || ky > 1)
                {
                    var x0 = x * kx; var x1 = x0 + kx;
                    var y0 = y * ky; var y1 = y0 + ky;
                    for (var yy = (int)y0; yy < Math.Min(sh, (int)Math.Ceiling(y1)); yy++)
                    {
                        var wy = Math.Min(y1, yy + 1) - Math.Max(y0, yy);
                        for (var xx = (int)x0; xx < Math.Min(sw, (int)Math.Ceiling(x1)); xx++)
                        {
                            var w = (Math.Min(x1, xx + 1) - Math.Max(x0, xx)) * wy;
                            Acc(xx, yy, w);
                        }
                    }
                }
                else
                {
                    var fx = Math.Clamp((x + 0.5) * kx - 0.5, 0, sw - 1);
                    var fy = Math.Clamp((y + 0.5) * ky - 0.5, 0, sh - 1);
                    int ix = (int)fx, iy = (int)fy;
                    int ix1 = Math.Min(sw - 1, ix + 1), iy1 = Math.Min(sh - 1, iy + 1);
                    double tx = fx - ix, ty = fy - iy;
                    Acc(ix, iy, (1 - tx) * (1 - ty)); Acc(ix1, iy, tx * (1 - ty));
                    Acc(ix, iy1, (1 - tx) * ty); Acc(ix1, iy1, tx * ty);
                }
                var o = (y * tw + x) * 4;
                if (wsum <= 0 || a <= 0) continue;
                dst[o] = (byte)Math.Round(b / a);
                dst[o + 1] = (byte)Math.Round(g / a);
                dst[o + 2] = (byte)Math.Round(r / a);
                dst[o + 3] = (byte)Math.Round(Math.Clamp(a / wsum, 0, 255));

                void Acc(int sx, int sy, double w)
                {
                    if (w <= 0) return;
                    var i = (sy * sw + sx) * 4;
                    var al = src[i + 3] * w;
                    b += src[i] * al; g += src[i + 1] * al; r += src[i + 2] * al; a += al; wsum += w;
                }
            }
        return dst;
    }

    // ------------------------------------------------------------------ SVG

    /// <summary>What goes in the middle of an SVG: a built-in icon's path (24 x 24) or a PNG picture.</summary>
    public sealed record SvgLogo(string? IconPath, string? PngBase64, int Width, int Height);

    /// <summary>
    /// The code as an SVG file, <paramref name="width"/> pixels wide by default (it scales to any
    /// size without blur). The frame caption is real text in <paramref name="fontFamily"/>.
    /// </summary>
    public static string Svg(QrMatrix m, QrDesign design, int width, SvgLogo? logo = null, string fontFamily = "Segoe UI, Helvetica, Arial, sans-serif")
    {
        const double U = 10; // SVG units per square: tidy numbers
        var s = Build(m, design, 1, logo is not null);
        var l = s.L;
        var d = s.D;
        var w = l.Width * U;
        var h = l.Height * U;
        var heightPx = Math.Round(width * l.Height / l.Width);
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"{width}\" height=\"{N(heightPx)}\" viewBox=\"0 0 {N(w)} {N(h)}\">\n");
        sb.Append("<defs>\n");
        var fill = PaintRef(sb, "qrFill", s.Fill, U);
        var frameFill = d.CustomEyeColors ? StyleColors.Hex(s.FrameFill.C1) : fill;
        var ballFill = d.CustomEyeColors ? StyleColors.Hex(s.BallFill.C1) : fill;
        var back = PaintRef(sb, "qrBack", s.Back, U);
        sb.Append("</defs>\n");

        // frame, background
        if (d.FrameKind != "none")
        {
            var frame = StyleColors.Hex(s.FramePaint.C1);
            switch (d.FrameKind)
            {
                case "box":
                    sb.Append($"<path fill=\"{frame}\" d=\"{RoundRectPath(0, 0, w, h, Radii.All((l.TileRadius + l.TileX) * U))}\"/>\n");
                    break;
                case "banner":
                {
                    var r = l.TileRadius * U;
                    var top = Math.Max(r, 0.5 * U);
                    var br = Math.Max(r, l.Caption.H * 0.18 * U);
                    sb.Append($"<path fill=\"{frame}\" d=\"{RoundRectPath(0, l.Tile * U - top, l.Tile * U, h - l.Tile * U + top, new Radii(0, 0, br, br))}\"/>\n");
                    break;
                }
                case "pill":
                    sb.Append($"<path fill=\"{frame}\" d=\"{RoundRectPath(l.Caption.X * U, l.Caption.Y * U, l.Caption.W * U, l.Caption.H * U, Radii.All(l.Caption.H * U / 2))}\"/>\n");
                    break;
            }
        }
        if (d.BackgroundMode != "none")
            sb.Append($"<path fill=\"{back}\" d=\"{RoundRectPath(l.TileX * U, l.TileY * U, l.Tile * U, l.Tile * U, Radii.All(l.TileRadius * U))}\"/>\n");

        // dots
        var dots = new StringBuilder();
        var eyeDots = new StringBuilder();
        var n = m.Size;
        var merge = d.DotShape == "square" && d.DotScale == 100;
        for (var y = 0; y < n; y++)
        {
            for (var x = 0; x < n; x++)
            {
                if (!DrawsDot(s, x, y)) continue;
                var target = m.EyeAt(x, y) >= 0 ? eyeDots : dots;
                if (merge && m.EyeAt(x, y) < 0)
                {
                    var run = 1;
                    while (x + run < n && m.EyeAt(x + run, y) < 0 && DrawsDot(s, x + run, y)) run++;
                    target.Append(RoundRectPath((l.CodeX + x) * U, (l.CodeY + y) * U, run * U, U, default));
                    x += run - 1;
                    continue;
                }
                target.Append(DotPath(Dot(s, x, y, d.DotShape), U));
            }
        }
        if (dots.Length > 0) sb.Append($"<path fill=\"{fill}\" d=\"{dots}\"/>\n");
        if (eyeDots.Length > 0) sb.Append($"<path fill=\"{frameFill}\" d=\"{eyeDots}\"/>\n");

        // eyes
        var frames = new StringBuilder();
        var balls = new StringBuilder();
        for (var e = 0; e < 3; e++)
        {
            var (ex, ey) = m.EyeOrigin(e);
            double ox = (l.CodeX + ex) * U, oy = (l.CodeY + ey) * U;
            if (d.EyeFrameShape != "dots")
            {
                var (kind, outer, inner) = EyeFrame(d.EyeFrameShape, e);
                if (kind == 1)
                {
                    frames.Append(CirclePath(ox + 3.5 * U, oy + 3.5 * U, 3.5 * U));
                    frames.Append(CirclePath(ox + 3.5 * U, oy + 3.5 * U, 2.5 * U));
                }
                else
                {
                    frames.Append(RoundRectPath(ox, oy, 7 * U, 7 * U, Scale(outer, U)));
                    frames.Append(RoundRectPath(ox + U, oy + U, 5 * U, 5 * U, Scale(inner, U)));
                }
            }
            double bx = ox + 2 * U, by = oy + 2 * U;
            Radii Leaf(double r) => e == 0 ? new Radii(r, 0, r, 0) : new Radii(0, r, 0, r);
            balls.Append(d.EyeBallShape switch
            {
                "rounded" => RoundRectPath(bx, by, 3 * U, 3 * U, Radii.All(0.8 * U)),
                "circle" => CirclePath(bx + 1.5 * U, by + 1.5 * U, 1.5 * U),
                "leaf" => RoundRectPath(bx, by, 3 * U, 3 * U, Leaf(1.5 * U)),
                "diamond" => PolygonPath(DiamondPts, bx - 0.35 * U, by - 0.35 * U, 3.7 * U),
                "octagon" => PolygonPath(OctagonPts, bx, by, 3 * U),
                _ => RoundRectPath(bx, by, 3 * U, 3 * U, default),
            });
        }
        if (frames.Length > 0) sb.Append($"<path fill=\"{frameFill}\" fill-rule=\"evenodd\" d=\"{frames}\"/>\n");
        sb.Append($"<path fill=\"{ballFill}\" d=\"{balls}\"/>\n");

        // logo
        if (s.HasLogo && logo is not null)
        {
            if (d.LogoPlate != "none")
            {
                var p = s.PlateBox;
                var plate = d.BackgroundMode == "gradient" ? back : StyleColors.Hex(s.Plate.C1);
                sb.Append(d.LogoPlate == "circle"
                    ? $"<path fill=\"{plate}\" d=\"{CirclePath(p.CX * U, p.CY * U, p.W / 2 * U)}\"/>\n"
                    : $"<path fill=\"{plate}\" d=\"{RoundRectPath(p.X * U, p.Y * U, p.W * U, p.H * U, Radii.All(s.PlateRadius * U))}\"/>\n");
            }
            var bxl = s.LogoBox;
            var (fx, fy, fw, fh) = Fit(Math.Max(1, logo.Width), Math.Max(1, logo.Height), bxl.X * U, bxl.Y * U, bxl.W * U, bxl.H * U);
            if (logo.IconPath is { Length: > 0 } icon)
            {
                var color = d.LogoColorMode == "color" ? StyleColors.Normalize(d.LogoColor, "#000000") : fill;
                sb.Append($"<path fill=\"{color}\" transform=\"translate({N(fx)} {N(fy)}) scale({N(fw / 24)})\" d=\"{icon}\"/>\n");
            }
            else if (logo.PngBase64 is { Length: > 0 } png)
            {
                var image = $"<image x=\"{N(fx)}\" y=\"{N(fy)}\" width=\"{N(fw)}\" height=\"{N(fh)}\" preserveAspectRatio=\"xMidYMid meet\" href=\"data:image/png;base64,{png}\" xlink:href=\"data:image/png;base64,{png}\"/>";
                if (d.LogoColorMode == "original")
                {
                    sb.Append(image).Append('\n');
                }
                else
                {
                    // Recolored: the picture (made white, see LogoForSvg) is a mask over the color or the code's gradient.
                    var color = d.LogoColorMode == "color" ? StyleColors.Normalize(d.LogoColor, "#000000") : fill;
                    sb.Append($"<mask id=\"qrLogo\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"{N(w)}\" height=\"{N(h)}\">{image}</mask>\n");
                    sb.Append($"<rect x=\"{N(fx)}\" y=\"{N(fy)}\" width=\"{N(fw)}\" height=\"{N(fh)}\" fill=\"{color}\" mask=\"url(#qrLogo)\"/>\n");
                }
            }
        }

        // caption
        if (d.FrameKind != "none" && d.FrameText.Length > 0)
        {
            var c = l.Caption;
            sb.Append($"<text x=\"{N(c.CX * U)}\" y=\"{N(c.CY * U)}\" text-anchor=\"middle\" dominant-baseline=\"central\" font-family=\"{Xml(fontFamily)}\" font-weight=\"700\" font-size=\"{N(FitFont(l, d.FrameText) * U)}\" fill=\"{StyleColors.Hex(StyleColors.Parse(d.FrameTextColor, 0xFFFFFF))}\">{Xml(d.FrameText)}</text>\n");
        }
        sb.Append("</svg>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Font size (in squares) for the caption: the layout's size, made smaller when a long text
    /// would not fit (assumes an average bold letter is about 0.62 em wide).
    /// </summary>
    public static double FitFont(Layout l, string text)
    {
        if (text.Length == 0) return l.CaptionFontSize;
        var room = l.Caption.W * 0.88;
        var needed = text.Length * 0.62 * l.CaptionFontSize;
        return needed <= room ? l.CaptionFontSize : l.CaptionFontSize * room / needed;
    }

    private static string PaintRef(StringBuilder defs, string id, Paint p, double u)
    {
        if (p.Mode == 0) return StyleColors.Hex(p.C1);
        if (p.Mode == 1)
        {
            defs.Append($"<linearGradient id=\"{id}\" gradientUnits=\"userSpaceOnUse\" x1=\"{N(p.X0 * u)}\" y1=\"{N(p.Y0 * u)}\" x2=\"{N((p.X0 + 2 * p.Len * p.Dx) * u)}\" y2=\"{N((p.Y0 + 2 * p.Len * p.Dy) * u)}\">");
        }
        else
        {
            defs.Append($"<radialGradient id=\"{id}\" gradientUnits=\"userSpaceOnUse\" cx=\"{N(p.Cx * u)}\" cy=\"{N(p.Cy * u)}\" r=\"{N(p.Radius * u)}\">");
        }
        defs.Append($"<stop offset=\"0\" stop-color=\"{StyleColors.Hex(p.C1)}\"/><stop offset=\"1\" stop-color=\"{StyleColors.Hex(p.C2)}\"/>");
        defs.Append(p.Mode == 1 ? "</linearGradient>\n" : "</radialGradient>\n");
        return $"url(#{id})";
    }

    private static Radii Scale(Radii r, double k) => new(r.TL * k, r.TR * k, r.BR * k, r.BL * k);

    private static string DotPath(DotShape d, double u) => d.Kind switch
    {
        1 => CirclePath((d.X + d.W / 2) * u, (d.Y + d.H / 2) * u, d.W / 2 * u),
        2 => PolygonPath(DiamondPts, d.X * u, d.Y * u, d.W * u),
        3 => PolygonPath(SparklePts, d.X * u, d.Y * u, d.W * u),
        _ => RoundRectPath(d.X * u, d.Y * u, d.W * u, d.H * u, Scale(d.R, u)),
    };

    private static string RoundRectPath(double x, double y, double w, double h, Radii r)
    {
        var sb = new StringBuilder();
        sb.Append($"M{N(x + r.TL)} {N(y)}H{N(x + w - r.TR)}");
        if (r.TR > 0) sb.Append($"A{N(r.TR)} {N(r.TR)} 0 0 1 {N(x + w)} {N(y + r.TR)}");
        sb.Append($"V{N(y + h - r.BR)}");
        if (r.BR > 0) sb.Append($"A{N(r.BR)} {N(r.BR)} 0 0 1 {N(x + w - r.BR)} {N(y + h)}");
        sb.Append($"H{N(x + r.BL)}");
        if (r.BL > 0) sb.Append($"A{N(r.BL)} {N(r.BL)} 0 0 1 {N(x)} {N(y + h - r.BL)}");
        sb.Append($"V{N(y + r.TL)}");
        if (r.TL > 0) sb.Append($"A{N(r.TL)} {N(r.TL)} 0 0 1 {N(x + r.TL)} {N(y)}");
        sb.Append('Z');
        return sb.ToString();
    }

    private static string CirclePath(double cx, double cy, double r) =>
        $"M{N(cx - r)} {N(cy)}A{N(r)} {N(r)} 0 1 0 {N(cx + r)} {N(cy)}A{N(r)} {N(r)} 0 1 0 {N(cx - r)} {N(cy)}Z";

    private static string PolygonPath(double[] pts, double ox, double oy, double scale)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < pts.Length / 2; i++)
            sb.Append(i == 0 ? 'M' : 'L').Append(N(ox + pts[2 * i] * scale)).Append(' ').Append(N(oy + pts[2 * i + 1] * scale));
        sb.Append('Z');
        return sb.ToString();
    }

    private static string N(double v)
    {
        var r = Math.Round(v, 2);
        if (r == 0) r = 0; // no "-0"
        return r.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Xml(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
