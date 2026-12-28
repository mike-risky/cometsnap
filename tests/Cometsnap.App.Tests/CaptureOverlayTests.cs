using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Cometsnap.App.Capture;
using Cometsnap.App.Services;
using Cometsnap.Core.Capture;
using Cometsnap.Core.Native;
using Cometsnap.Core.Settings;
using Xunit.Abstractions;

namespace Cometsnap.App.Tests;

/// <summary>Opens the real capture window on the real desktop (the CI runner has one).</summary>
public class CaptureOverlayTests(ITestOutputHelper output)
{
    [Fact]
    public void Overlay_covers_every_screen_and_shows_itself() => OnUiThread(() =>
    {
        var overlay = Open(out var screen);
        Pump(600);
        Assert.Equal(screen.Bounds, BoundsOf(overlay));
        Assert.False(IsCloaked(overlay));
        overlay.Cancel();
        overlay.Close();
    });

    [Fact]
    public void Nothing_can_shrink_or_move_the_open_overlay() => OnUiThread(() =>
    {
        var overlay = Open(out var screen);
        Pump(300);
        Win32.SetWindowPos(Handle(overlay), IntPtr.Zero, 50, 50, 300, 200, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        Assert.Equal(screen.Bounds, BoundsOf(overlay));
        overlay.Cancel();
        overlay.Close();
    });

    [Fact]
    public void A_confined_pointer_is_freed_without_a_mouse_move() => OnUiThread(() =>
    {
        var overlay = Open(out var screen);
        Pump(300);
        var small = new RECT { Left = 0, Top = 0, Right = 100, Bottom = 100 };
        ClipCursor(ref small);
        Pump(300);
        Assert.True(Win32.GetClipCursor(out var clip));
        Assert.True(clip.Width >= screen.Bounds.Width && clip.Height >= screen.Bounds.Height, $"still {clip.Width}x{clip.Height}");
        overlay.Cancel();
        overlay.Close();
    });

    [Fact]
    public void Alt_F4_cancels_the_capture_and_a_new_window_opens_fine() => OnUiThread(() =>
    {
        var overlay = Open(out _);
        var cancelled = false;
        overlay.Cancelled += () => cancelled = true;
        overlay.Close();
        Pump(200);
        Assert.True(cancelled);
        Assert.False(overlay.IsCapturing);
        overlay.Close();
        var next = Open(out _);
        Assert.True(next.IsCapturing);
        next.Cancel();
        next.Close();
    });

    [Fact]
    public void A_new_window_per_capture_stays_quick() => OnUiThread(() =>
    {
        var times = new List<long>();
        for (var i = 0; i < 12; i++)
        {
            var sw = Stopwatch.StartNew();
            var overlay = Open(out _);
            times.Add(sw.ElapsedMilliseconds);
            Pump(60);
            overlay.Cancel();
            overlay.Close();
        }
        output.WriteLine("New window + open, ms: " + string.Join(", ", times));
        Assert.True(times.Skip(2).Order().ElementAt(5) < 500, "median too slow: " + string.Join(", ", times));
    });

    [Fact]
    public void Copying_never_waits_for_a_busy_clipboard() => OnUiThread(() =>
    {
        var image = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgr32, null, Enumerable.Repeat((byte)0x7F, 32).ToArray(), 16);
        image.Freeze();
        using var held = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            for (var i = 0; i < 100 && !OpenClipboard(IntPtr.Zero); i++) Thread.Sleep(10);
            held.Set();
            Thread.Sleep(500);
            CloseClipboard();
        });
        holder.Start();
        held.Wait();
        var sw = Stopwatch.StartNew();
        var copying = ClipboardService.SetImageAsync(image);
        Assert.True(sw.ElapsedMilliseconds < 200, $"blocked for {sw.ElapsedMilliseconds} ms");
        Assert.False(copying.IsCompleted);
        Assert.True(copying.Wait(5000) && copying.Result);
        holder.Join();
        var back = Clipboard.GetImage();
        Assert.Equal((4, 2), (back!.PixelWidth, back.PixelHeight));
        Assert.True(Clipboard.ContainsData("PNG"));
        Assert.True(ClipboardService.SetText("héllo ☄"));
        Assert.Equal("héllo ☄", Clipboard.GetText());
    });

    private static CaptureOverlay Open(out FrozenScreen screen)
    {
        var overlay = new CaptureOverlay();
        overlay.Prewarm();
        screen = FrozenScreen.CaptureVirtualScreen();
        overlay.Begin(screen, WindowFinder.Snapshot(0), Monitors.All(), new AppSettings());
        return overlay;
    }

    private static IntPtr Handle(Window w) => new WindowInteropHelper(w).Handle;

    private static Core.Geometry.PixelRect BoundsOf(Window w)
    {
        Win32.GetWindowRect(Handle(w), out var r);
        return Core.Geometry.PixelRect.FromEdges(r.Left, r.Top, r.Right, r.Bottom);
    }

    private static bool IsCloaked(Window w) =>
        Win32.DwmGetWindowAttribute(Handle(w), Win32.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void OnUiThread(Action test)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.ResourceAssembly ??= typeof(CaptureOverlay).Assembly;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                test();
            }
            catch (Exception ex) { failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    [DllImport("user32.dll")] private static extern bool ClipCursor(ref RECT rect);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
}
