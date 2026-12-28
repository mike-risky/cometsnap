using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.ShareX;

namespace Cometsnap.App.Services;

/// <summary>
/// Copies through ShareX's plain Win32 clipboard code. WPF's own clipboard retries for seconds on the app's
/// main thread while another app holds the clipboard, which froze Cometsnap after a capture.
/// </summary>
public static class ClipboardService
{
    private static readonly object Gate = new();
    private static int _latest;

    /// <summary>
    /// Puts the image on the clipboard as a bitmap (Word, Outlook, Paint) and as PNG
    /// (Teams, browsers, Slack keep it lossless that way). A styled capture with see-through
    /// corners keeps them in the PNG; the bitmap, which has no transparency, gets a white backdrop
    /// instead of black corners.
    /// </summary>
    public static bool SetImage(BitmapSource image) => WriteImage(image, Interlocked.Increment(ref _latest));

    /// <summary>
    /// The same in the background, so the app never waits for the clipboard. When something else is
    /// copied meanwhile, the newest one wins.
    /// </summary>
    public static Task<bool> SetImageAsync(BitmapSource image)
    {
        if (!image.IsFrozen)
        {
            if (!image.CanFreeze) return Task.FromResult(SetImage(image));
            image.Freeze();
        }
        var turn = Interlocked.Increment(ref _latest);
        return Task.Run(() => WriteImage(image, turn));
    }

    public static bool SetText(string text)
    {
        var turn = Interlocked.Increment(ref _latest);
        return Write(turn, () => ShareXClipboard.SetText(text));
    }

    private static bool WriteImage(BitmapSource image, int turn)
    {
        try
        {
            var flat = Cometsnap.Core.Styling.StyledBitmaps.Flatten(image);
            if (flat.Format != PixelFormats.Bgr32) flat = new FormatConvertedBitmap(flat, PixelFormats.Bgr32, null, 0);
            var stride = flat.PixelWidth * 4;
            var pixels = new byte[stride * flat.PixelHeight];
            flat.CopyPixels(pixels, stride, 0);
            var dib = ShareXClipboard.CreateDib(pixels, flat.PixelWidth, flat.PixelHeight, stride);
            var png = EncodePng(image);
            return Write(turn, () => ShareXClipboard.SetImage(png, dib));
        }
        catch (Exception ex)
        {
            Log.Error("Clipboard write failed", ex);
            return false;
        }
    }

    private static byte[]? EncodePng(BitmapSource image)
    {
        try
        {
            using var png = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(png);
            return png.ToArray();
        }
        catch (Exception ex)
        {
            Log.Error("PNG clipboard format failed", ex);
            return null;
        }
    }

    private static bool Write(int turn, Func<bool> write)
    {
        lock (Gate)
        {
            // Something newer was copied while this one was being prepared: leave that one alone.
            return turn != Volatile.Read(ref _latest) || write();
        }
    }
}
