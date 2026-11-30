using System.Runtime.InteropServices;
using Cometsnap.Core.Text;
using Xunit.Abstractions;

namespace Cometsnap.Core.Tests;

/// <summary>
/// Runs Windows' real OCR engine through the small WinRT bridge (WindowsOcr), on text drawn with GDI.
/// The CI runner is Windows, so this checks every call of the bridge for real.
/// </summary>
public class WindowsOcrTests
{
    private readonly ITestOutputHelper _output;

    public WindowsOcrTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Engine_statics_answer()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.True(WindowsOcr.MaxImageDimension() >= 1000);
    }

    [Fact]
    public async Task Reads_text_drawn_on_a_picture()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var engine = WindowsOcr.TryCreate();
        if (engine is null)
        {
            _output.WriteLine("This PC has no OCR language installed: only the engine lookup was checked.");
            return;
        }
        _output.WriteLine($"OCR language: {engine.LanguageTag}");
        Assert.False(string.IsNullOrEmpty(engine.LanguageTag));

        const int width = 1000, height = 160;
        var pixels = DrawText("Hello Cometsnap 2026", width, height);
        var lines = await engine.RecognizeAsync(pixels, width, height);
        foreach (var line in lines) _output.WriteLine($"{line.Text} @ {line.Left:0},{line.Top:0}-{line.Bottom:0}");

        var line0 = Assert.Single(lines);
        Assert.Contains("Cometsnap", line0.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("2026", line0.Text);
        Assert.InRange(line0.Left, 0, 200);
        Assert.InRange(line0.Top, 0, height);
        Assert.True(line0.Bottom > line0.Top);

        // A blank picture has no lines (and doesn't throw).
        var blank = new byte[width * height * 4];
        Array.Fill(blank, (byte)255);
        Assert.Empty(await engine.RecognizeAsync(blank, width, height));
    }

    /// <summary>Black text on white, as opaque BGRA rows.</summary>
    private static byte[] DrawText(string text, int width, int height)
    {
        var dc = CreateCompatibleDC(IntPtr.Zero);
        var info = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = width, biHeight = -height, // top-down
            biPlanes = 1, biBitCount = 32,
        };
        var bitmap = CreateDIBSection(dc, ref info, 0, out var bits, IntPtr.Zero, 0);
        var oldBitmap = SelectObject(dc, bitmap);
        var font = CreateFontW(-64, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Arial");
        var oldFont = SelectObject(dc, font);
        try
        {
            PatBlt(dc, 0, 0, width, height, 0x00FF0062); // WHITENESS
            SetTextColor(dc, 0);
            SetBkColor(dc, 0xFFFFFF);
            TextOutW(dc, 40, 40, text, text.Length);
            GdiFlush();
            var pixels = new byte[width * height * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return pixels;
        }
        finally
        {
            SelectObject(dc, oldFont);
            SelectObject(dc, oldBitmap);
            DeleteObject(font);
            DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool PatBlt(IntPtr dc, int x, int y, int w, int h, uint rop);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr dc, uint color);
    [DllImport("gdi32.dll")] private static extern uint SetBkColor(IntPtr dc, uint color);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern bool TextOutW(IntPtr dc, int x, int y, string text, int length);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
        uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);
}

public class PackagePathsTests
{
    [Fact]
    public void Reads_the_version_from_a_package_full_name() =>
        Assert.Equal(new Version(11, 2409, 25, 0),
            Cometsnap.Core.Native.PackagePaths.VersionOf("Microsoft.ScreenSketch_11.2409.25.0_x64__8wekyb3d8bbwe"));

    [Fact]
    public void A_missing_app_has_no_folders()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Empty(Cometsnap.Core.Native.PackagePaths.ForFamily("Cometsnap.NoSuchApp_0000000000000"));
    }
}
