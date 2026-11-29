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
                if (msg.message == WM_REHOOK)
                {
                    Unhook();
                    Hook();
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
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
        return true;
    }

    public void Uninstall()
    {
        if (_thread is not { } thread) return;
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

    private void Rehook()
    {
        if (_thread is not null) Win32.PostThreadMessage(_threadId, WM_REHOOK, IntPtr.Zero, IntPtr.Zero);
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

    private void Unhook()
    {
        if (_hook == IntPtr.Zero) return;
        Win32.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
            if (info.vkCode == Win32.VK_SNAPSHOT && (info.flags & Win32.LLKHF_INJECTED) == 0)
            {
                var msg = wParam.ToInt32();
                var isDown = msg is Win32.WM_KEYDOWN or Win32.WM_SYSKEYDOWN;
                var isUp = msg is Win32.WM_KEYUP or Win32.WM_SYSKEYUP;

                // Win+Print Screen stays Windows' own "save screenshot" shortcut.
                if (Win32.IsKeyDown(Win32.VK_LWIN) || Win32.IsKeyDown(Win32.VK_RWIN))
                    return Win32.CallNextHookEx(_hook, nCode, wParam, lParam);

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
        return Win32.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();
}
