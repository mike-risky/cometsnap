using System.Runtime.InteropServices;
using System.Windows.Threading;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.Native;

namespace Cometsnap.App.Services;

/// <summary>
/// Owns the Print Screen key with a low-level keyboard hook. The hook sees the key before
/// any registered hotkey does, so this works even when Windows' Snipping Tool, OneDrive or
/// another screenshot tool already claimed Print Screen. Ctrl and Alt variants are passed
/// through as separate actions; the key is swallowed so the other tool never sees it.
/// </summary>
public sealed class PrintScreenHook : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly Action _plain;
    private readonly Action _ctrl;
    private readonly Action _alt;
    private readonly Win32.LowLevelKeyboardProc _proc; // kept alive: the hook holds a raw pointer to it
    private IntPtr _hook;
    private bool _down;

    public PrintScreenHook(Dispatcher dispatcher, Action plain, Action ctrl, Action alt)
    {
        _dispatcher = dispatcher;
        _plain = plain;
        _ctrl = ctrl;
        _alt = alt;
        _proc = HookProc;
    }

    /// <summary>Optional: Shift+Print Screen (start / stop a video recording).</summary>
    public Action? Shift { get; set; }

    /// <summary>Optional: Ctrl+Shift+Print Screen (start / stop a GIF recording).</summary>
    public Action? CtrlShift { get; set; }

    /// <summary>Optional: Ctrl+Alt+Print Screen (scrolling capture).</summary>
    public Action? CtrlAlt { get; set; }

    /// <summary>
    /// Also take Win+Shift+S, Windows' own "open Snipping Tool" shortcut. Many keyboards and their
    /// software (a "screenshot" key, Logitech Options+, Copilot keyboards...) send Win+Shift+S instead
    /// of Print Screen, so Snipping Tool opened however well Cometsnap held Print Screen.
    /// </summary>
    public Func<bool>? TakeSnipShortcut { get; set; }

    public bool IsInstalled => _thread is not null;

    // The hook lives on its own small thread with its own message loop. Windows calls a
    // low-level hook on the thread that installed it and skips the hook (passing the key on to
    // Snipping Tool) if that thread does not answer within about a second. On the UI thread that
    // happened on the first Print Screen after a long sleep, while Windows paged the app back in:
    // Snipping Tool opened instead, and its selection cannot leave the screen it starts on.
    private Thread? _thread;
    private uint _threadId;

    private const uint WM_QUIT = 0x0012;
    private const uint WM_REHOOK = 0x8000 + 1; // WM_APP + 1
    private const uint WM_REFRESH = 0x8000 + 2; // WM_APP + 2: the quiet periodic re-hook

    // Windows silently drops a low-level hook it finds too slow (and says nothing), and a hook
    // another app installs later runs before ours and can eat Print Screen first. Hooking again
    // every few seconds puts Cometsnap back at the front and brings a dropped hook back.
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(10);
    private System.Threading.Timer? _refreshTimer;

    public bool Install()
    {
        if (_thread is not null) return true;
        var ready = new ManualResetEventSlim();
        var ok = false;
        var thread = new Thread(() =>
        {
            _threadId = Win32.GetCurrentThreadId();
            // Make sure this thread has a message queue before anyone posts to it.
            Win32.PeekMessage(out _, IntPtr.Zero, 0, 0, Win32.PM_NOREMOVE);
            ok = Hook();
            ready.Set();
            if (!ok) return;
            while (Win32.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message is WM_REHOOK or WM_REFRESH)
                {
                    Refresh(quiet: msg.message == WM_REFRESH);
                    Exercise();
                    continue;
                }
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
            }
            Unhook();
        })
        {
            IsBackground = true,
            Name = "Cometsnap Print Screen hook",
            Priority = ThreadPriority.Highest,
        };
        thread.Start();
        ready.Wait();
        if (!ok) return false;
        _thread = thread;
        _refreshTimer = new System.Threading.Timer(_ => PostToHookThread(WM_REFRESH), null, RefreshEvery, RefreshEvery);
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
        return true;
    }

    public void Uninstall()
    {
        if (_thread is not { } thread) return;
        _refreshTimer?.Dispose();
        _refreshTimer = null;
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
        Win32.PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        thread.Join(2000);
        _thread = null;
    }

    // Windows can drop a low-level hook it considers too slow, and nothing tells us. Hook again
    // after the PC wakes up or is unlocked, the moments when that is most likely to have happened.
    private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume) Rehook();
    }

    private void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionUnlock or Microsoft.Win32.SessionSwitchReason.ConsoleConnect)
            Rehook();
    }

    /// <summary>Hooks again from the hook's own thread (and runs its key path once, see <see cref="Exercise"/>).</summary>
    public void Rehook() => PostToHookThread(WM_REHOOK);

    private void PostToHookThread(uint message)
    {
        if (_thread is not null) Win32.PostThreadMessage(_threadId, message, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// Print Screen reached Windows' hotkey (Cometsnap's backup registration) instead of the hook:
    /// the hook was dropped or another app's hook got in first. Hook again right away.
    /// </summary>
    public void ReportBypassed()
    {
        Log.Info("Print Screen went past the hook (dropped by Windows or taken by another app): hooking again");
        Rehook();
    }

    private bool Hook()
    {
        _hook = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _proc, Win32.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            Log.Error($"Print Screen hook failed (error {Marshal.GetLastWin32Error()})");
        else
            Log.Info("Print Screen hook installed");
        return _hook != IntPtr.Zero;
    }

    /// <summary>
    /// Hooks again: the new hook goes in first and the old one comes out after, so there is never a
    /// moment without one. The newest hook runs first, so this also puts Cometsnap back in front.
    /// </summary>
    private void Refresh(bool quiet)
    {
        var old = _hook;
        var fresh = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _proc, Win32.GetModuleHandle(null), 0);
        if (fresh == IntPtr.Zero)
        {
            Log.Error($"Print Screen re-hook failed (error {Marshal.GetLastWin32Error()}), keeping the old hook");
            return;
        }
        _hook = fresh;
        if (old != IntPtr.Zero) Win32.UnhookWindowsHookEx(old);
        if (!quiet) Log.Info("Print Screen hook installed again");
    }

    private void Unhook()
    {
        if (_hook == IntPtr.Zero) return;
        Win32.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam) => Handle(nCode, wParam, lParam, real: true);

    /// <summary>
    /// After a break with no typing, Windows moves the code that answers a key press out of RAM.
    /// The first screenshot key then has to wait for it to be read back from disk; if that takes
    /// longer than Windows gives a low-level hook, Windows skips Cometsnap and hands the key to
    /// Snipping Tool, whose selection is stuck on one screen. So every time the hook is refreshed
    /// (every few seconds, on the hook's thread), run the same path once with a key nobody presses.
    /// Recently used code is the last thing Windows takes out of RAM, and the process keeps a
    /// minimum amount of RAM too (see <see cref="StayResident"/>).
    /// </summary>
    private void Exercise()
    {
        if (_down || _snipDown) return; // a real key is mid-press: leave its state alone
        var info = new Win32.KBDLLHOOKSTRUCT { vkCode = Win32.VK_UNASSIGNED_E8, flags = Win32.LLKHF_INJECTED };
        var buffer = Marshal.AllocHGlobal(Marshal.SizeOf<Win32.KBDLLHOOKSTRUCT>());
        try
        {
            Marshal.StructureToPtr(info, buffer, false);
            Handle(0, (IntPtr)Win32.WM_KEYUP, buffer, real: false);
            HandleSnipShortcut(info, Win32.WM_KEYUP);
            _ = Win32.IsKeyDown(Win32.VK_LWIN) | Win32.IsKeyDown(Win32.VK_RWIN) | Win32.IsKeyDown(Win32.VK_SHIFT)
                | Win32.IsKeyDown(Win32.VK_CONTROL) | Win32.IsKeyDown(Win32.VK_MENU);
            // The hand-off to the app's own thread, which a key press makes too.
            _dispatcher.BeginInvoke(DispatcherPriority.Background, static () => { });
        }
        catch
        {
            // Only keeping things warm.
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <param name="real">False for <see cref="Exercise"/>: never passes the made-up key on to other hooks.</param>
    private IntPtr Handle(int nCode, IntPtr wParam, IntPtr lParam, bool real)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
            if (info.vkCode == Win32.VK_S && HandleSnipShortcut(info, wParam.ToInt32())) return (IntPtr)1;
            if (info.vkCode == Win32.VK_SNAPSHOT && (info.flags & Win32.LLKHF_INJECTED) != 0)
                Note("Print Screen sent by software (injected), left alone");
            if (info.vkCode == Win32.VK_SNAPSHOT && (info.flags & Win32.LLKHF_INJECTED) == 0)
            {
                var msg = wParam.ToInt32();
                var isDown = msg is Win32.WM_KEYDOWN or Win32.WM_SYSKEYDOWN;
                var isUp = msg is Win32.WM_KEYUP or Win32.WM_SYSKEYUP;

                // Win+Print Screen stays Windows' own "save screenshot" shortcut.
                if (Win32.IsKeyDown(Win32.VK_LWIN) || Win32.IsKeyDown(Win32.VK_RWIN))
                    return real ? Win32.CallNextHookEx(_hook, nCode, wParam, lParam) : IntPtr.Zero;

                if (isDown && !_down)
                {
                    _down = true;
                    var shift = Win32.IsKeyDown(Win32.VK_SHIFT);
                    var ctrl = Win32.IsKeyDown(Win32.VK_CONTROL);
                    var alt = Win32.IsKeyDown(Win32.VK_MENU);
                    var action = ctrl && alt && !shift && CtrlAlt is not null ? CtrlAlt
                        : shift && ctrl && CtrlShift is not null ? CtrlShift
                        : shift && !ctrl && Shift is not null ? Shift
                        : ctrl ? _ctrl
                        : Win32.IsKeyDown(Win32.VK_MENU) ? _alt
                        : _plain;
                    // Never do real work inside the hook: Windows drops slow hooks.
                    _dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
                    {
                        try { action(); }
                        catch (Exception ex) { Log.Error("Print Screen action failed", ex); }
                    });
                }
                else if (isUp)
                {
                    _down = false;
                }
                return (IntPtr)1; // swallow it
            }
        }
        return real ? Win32.CallNextHookEx(_hook, nCode, wParam, lParam) : IntPtr.Zero;
    }

    private bool _snipDown;

    /// <summary>Win+Shift+S (no Ctrl or Alt): Cometsnap's region capture instead of Snipping Tool. True = swallowed.</summary>
    private bool HandleSnipShortcut(Win32.KBDLLHOOKSTRUCT info, int msg)
    {
        var isDown = msg is Win32.WM_KEYDOWN or Win32.WM_SYSKEYDOWN;
        var isUp = msg is Win32.WM_KEYUP or Win32.WM_SYSKEYUP;
        if (isUp && _snipDown)
        {
            _snipDown = false;
            return true; // its down was ours, so the up is too
        }
        if (!isDown) return false;
        var win = Win32.IsKeyDown(Win32.VK_LWIN) || Win32.IsKeyDown(Win32.VK_RWIN);
        if (!win || !Win32.IsKeyDown(Win32.VK_SHIFT) || Win32.IsKeyDown(Win32.VK_CONTROL) || Win32.IsKeyDown(Win32.VK_MENU))
            return false;
        var injected = (info.flags & Win32.LLKHF_INJECTED) != 0;
        if (TakeSnipShortcut?.Invoke() != true)
        {
            Note($"Win+Shift+S pressed{(injected ? " (sent by software)" : "")}: left to Snipping Tool (setting off)");
            return false;
        }
        if (_snipDown) return true; // auto-repeat
        _snipDown = true;
        Note($"Win+Shift+S pressed{(injected ? " (sent by software)" : "")}: Cometsnap captures");
        // Tap an unassigned key so letting go of Win doesn't open the Start menu.
        Win32.keybd_event(Win32.VK_UNASSIGNED_E8, 0, 0, UIntPtr.Zero);
        Win32.keybd_event(Win32.VK_UNASSIGNED_E8, 0, Win32.KEYEVENTF_KEYUP, UIntPtr.Zero);
        _dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            try { _plain(); }
            catch (Exception ex) { Log.Error("Win+Shift+S action failed", ex); }
        });
        return true;
    }

    private readonly Dictionary<string, DateTime> _noted = new();

    /// <summary>Logs a key event at most once a minute per kind, off the hook thread (the hook must stay fast).</summary>
    private void Note(string what)
    {
        var now = DateTime.UtcNow;
        if (_noted.TryGetValue(what, out var last) && now - last < TimeSpan.FromMinutes(1)) return;
        _noted[what] = now;
        ThreadPool.QueueUserWorkItem(_ => Log.Info(what));
    }

    public void Dispose() => Uninstall();
}
