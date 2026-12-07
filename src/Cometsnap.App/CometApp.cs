using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Cometsnap.App.Capture;
using Cometsnap.App.Editing;
using Cometsnap.App.Fun;
using Cometsnap.App.Onboarding;
using Cometsnap.App.Preferences;
using Cometsnap.App.Recording;
using Cometsnap.App.Services;
using Cometsnap.App.Theme;
using Cometsnap.App.Tray;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.Fun;
using Cometsnap.Core.Native;
using Cometsnap.Core.Settings;
using Cometsnap.Core.Storage;
using Cometsnap.Core.Styling;
using Cometsnap.Core.Takeover;
using Cometsnap.Editor;
using Cometsnap.Video;
using Cometsnap.Core.Localization;

namespace Cometsnap.App;

/// <summary>
/// The resident tray application. Everything heavy (overlay, flyout) is created once
/// and kept hidden, so showing it later is instant.
/// </summary>
public sealed class CometApp : Application
{
    private HwndSource? _host;
    private TrayIcon? _tray;
    private TrayMenu? _menu;
    private HotkeyManager? _hotkeys;
    private TrayFlyout? _flyout;
    private SoundService? _sounds;
    private CometFlight? _comet;
    private PrintScreenHook? _printScreen;
    private EditCard? _card;
    private Season _season;
    private bool _neonTray;
    private DispatcherTimer? _seasonTimer;
    private SettingsWindow? _settingsWindow;
    private readonly HashSet<string> _failedHotkeys = new(StringComparer.OrdinalIgnoreCase);

    public static new CometApp Current => (CometApp)Application.Current;

    public AppPaths Paths { get; private set; } = null!;
    public AppSettings Settings { get; private set; } = null!;
    public CaptureController Capture { get; private set; } = null!;
    public RecentCaptures Recent { get; private set; } = null!;
    public ThumbnailCache Thumbnails { get; private set; } = null!;
    public RecordingController Recorder { get; private set; } = null!;
    public ScrollingCapture Scrolling { get; private set; } = null!;

    /// <summary>Text of the hotkey that actually works for region capture (shown in menus).</summary>
    public string? RegionHotkeyText { get; private set; }

    public string CapturesFolder =>
        string.IsNullOrWhiteSpace(Settings.CapturesFolder) ? Paths.DefaultCapturesDirectory : Settings.CapturesFolder;

    /// <summary>Folder picked in the last "Ask where to save" dialog (this session only).</summary>
    public string? LastSaveFolder { get; set; }

    /// <summary>The {counter} value the next saved capture will get.</summary>
    public int PeekNameCounter() => Math.Max(0, Settings.NameCounter) + 1;

    /// <summary>Uses up a {counter} value (only when the name pattern has one) and returns it.</summary>
    public int TakeNameCounter()
    {
        var next = PeekNameCounter();
        if (FileNamePattern.UsesCounter(Settings.FileNamePattern))
        {
            Settings.NameCounter = next;
            TrySaveSettings();
        }
        return next;
    }

    /// <summary>A free path for a new capture, under the user's name pattern and format.</summary>
    public string NextCapturePath(DateTime when) =>
        SnapNaming.NextFreePath(CapturesFolder, when, Settings.FileNamePattern,
            SnapNaming.ExtensionFor(Settings.ImageFormat), TakeNameCounter());

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var sw = Stopwatch.StartNew();
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        Paths = AppPaths.ForCurrentProcess();
        Paths.EnsureCreated();
        Log.Initialize(Paths.LogFile);
        Log.Info($"Cometsnap {Version} starting (portable: {Paths.IsPortable})");

        DispatcherUnhandledException += OnUnhandledException;
        // Windows 11 slows idle background apps down; the first capture after a quiet spell
        // must open as fast as the rest, so opt out (no cost while Cometsnap is idle).
        Win32.DisableExecutionSpeedThrottling();

        var firstRun = !File.Exists(Paths.SettingsFile);
        var tookSettingsAlong = firstRun && Paths.IsPortable && TakeSettingsAlong();
        Settings = AppSettings.Load(Paths.SettingsFile);
        if (firstRun && Paths.IsPortable) UsePortableDefaults(tookSettingsAlong);
        L.Use(Settings.Language);
        UseMinimalLook(Settings.MinimalMode);
        Theme.CaptureLook.Use(Settings.CaptureTheme);
        Log.Info($"Language: {L.Language}");
        TrySaveSettings(); // writes defaults on first run and keeps upgrades of older files

        _host = HiddenHost.Create();
        Capture = new CaptureController(this);
        Scrolling = new ScrollingCapture(this);
        Recent = new RecentCaptures(Math.Clamp(Settings.RecentCount, 6, 200));
        Thumbnails = new ThumbnailCache(Paths.ThumbnailCacheDirectory);
        _ = Task.Run(() => Recent.Load(CapturesFolder));

        _sounds = new SoundService();
        _comet = new CometFlight();
        _card = NewEditCard();
        Capture.CaptureTaken += OnCaptureTaken;
        Capture.CaptureStored += (path, image) =>
        {
            Thumbnails.Prime(path, image);
            Recent.Add(path);
            _card?.SetSaved(path, image);
        };

        _tray = new TrayIcon(_host, "Cometsnap");
        Recorder = new RecordingController(this, _tray);
        _menu = new TrayMenu(this);
        _flyout = new TrayFlyout(this, Recent, Thumbnails);
        _flyout.Prewarm();
        ApplySeason();
        _seasonTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _seasonTimer.Tick += (_, _) => ApplySeason();
        _seasonTimer.Start();
        Updates = new Cometsnap.App.Updates.UpdateService(this);
        Updates.Start();
        if (!Settings.SnapCountSeeded) SeedSnapCount();
        _tray.ContextMenuRequested += (_, _) => ShowTrayMenu();
        _tray.Activated += () =>
        {
            if (Recorder.IsRecording) Recorder.Stop(); // a click on the pulsing icon stops the recording
            else _flyout.Toggle(_tray.GetIconRect());
        };

        _hotkeys = new HotkeyManager(_host);
        _printScreen = new PrintScreenHook(Dispatcher, Capture.StartRegion, Capture.CaptureFullscreen, Capture.CaptureActiveWindow)
        {
            Shift = () => Recorder.ToggleRegion(RecordingFormat.Mp4),
            CtrlShift = () => Recorder.ToggleRegion(RecordingFormat.Gif),
            CtrlAlt = Scrolling.Start,
            TakeSnipShortcut = () => Settings.TakeOverSnipShortcut,
        };
        KeepSnippingToolOffPrintScreen(reregister: false);
        var printScreenOk = RegisterHotkeys(announce: Settings.ReplaceOfferAnswered);
        _printScreenGuard = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _printScreenGuard.Tick += (_, _) => KeepSnippingToolOffPrintScreen();
        _printScreenGuard.Start();
        Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) =>
        {
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock)
                Dispatcher.BeginInvoke(() => KeepSnippingToolOffPrintScreen());
        };

        ListenForScreensWaking();
        ListenForOtherLaunches();
        var fromInstaller = !Paths.IsPortable && TakeInstallerChoices();
        ApplyStartWithWindows(userAsked: fromInstaller);
        Log.Info($"Started in {sw.ElapsedMilliseconds} ms");

        // Right after Setup, always show the replace step, so installing (or reinstalling) is clear.
        var afterInstall = e.Args.Any(a => a.Equals("--after-install", StringComparison.OrdinalIgnoreCase));
        if (afterInstall || !Settings.ReplaceOfferAnswered)
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => OfferReplace(printScreenOk, afterInstall));
        // Started by Setup after an in-app update: say it worked.
        if (e.Args.Any(a => a.Equals("--updated", StringComparison.OrdinalIgnoreCase)))
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                Notify(Paths.IsPortable ? L.F("Cometsnap {0} is here", Version) : L.F("Cometsnap {0} is installed", Version),
                    L.T("It lives here in the tray. Press Print Screen to capture.")));
    }

    private uint _screensState = 1;

    /// <summary>
    /// After a break with the screens off, Windows has moved much of the idle app out of RAM, and the
    /// first screenshot key could reach Snipping Tool before Cometsnap answered. The moment the screens
    /// come back on (before any key is pressed), hook the key again, warm the capture window up and keep
    /// the app in RAM. Waking from sleep and unlocking are already covered elsewhere.
    /// </summary>
    private void ListenForScreensWaking()
    {
        if (_host is null) return;
        _host.AddHook(OnHostMessage);
        if (Win32.ListenForScreensOnOff(_host.Handle) == IntPtr.Zero)
            Log.Error("Could not listen for the screens turning on");
        // Once things have settled after start, keep what the app uses in RAM.
        var pinLater = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(20) };
        pinLater.Tick += (_, _) => { pinLater.Stop(); StayResident.Pin(); };
        pinLater.Start();
    }

    private IntPtr OnHostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_POWERBROADCAST && wParam.ToInt32() == Win32.PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
        {
            var setting = Marshal.PtrToStructure<Win32.POWERBROADCAST_SETTING>(lParam);
            if (setting.PowerSetting == Win32.GUID_CONSOLE_DISPLAY_STATE)
            {
                var was = _screensState;
                _screensState = setting.Data;
                if (setting.Data == 1 && was != 1)
                {
                    Log.Info("Screens on: hooking the screenshot key again and warming the capture up");
                    _printScreen?.Rehook();
                    Capture.WarmSoon();
                    StayResident.Pin();
                }
            }
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// First start of portable Cometsnap: when this PC already has Cometsnap settings (an earlier
    /// download or the installed app), copy them into the portable folder so nothing has to be set up
    /// again. Only reads AppData, never writes there. Returns true when settings were copied.
    /// </summary>
    private bool TakeSettingsAlong()
    {
        try
        {
            if (!File.Exists(Paths.UserSettingsFile)) return false;
            File.Copy(Paths.UserSettingsFile, Paths.SettingsFile, overwrite: false);
            Log.Info("Portable: took the settings from AppData along");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Could not take the settings along", ex);
            return false;
        }
    }

    /// <summary>
    /// Portable leaves no trace on the PC unless you ask: it doesn't start with Windows and doesn't
    /// change other capture tools (both stay one click away, in Settings and the tray menu). Print
    /// Screen still opens Cometsnap while it runs: the keyboard hook lives only in this process.
    /// </summary>
    private void UsePortableDefaults(bool tookSettingsAlong)
    {
        var exe = Environment.ProcessPath ?? "";
        // Settings copied from an earlier portable download that already starts with Windows from
        // this very file keep doing so; anything else starts off.
        Settings.StartWithWindows = tookSettingsAlong && Settings.StartWithWindows
            && exe.Length > 0 && CaptureTools.IsCometsnapStartingWithWindows(exe);
        if (!tookSettingsAlong) Settings.TakeOverPrintScreen = true;
        Settings.ReplaceOfferAnswered = true;
        Log.Info($"Portable first start (settings taken along: {tookSettingsAlong})");
    }

    /// <summary>
    /// Setup leaves its "Start with Windows" answer in HKCU\Software\Cometsnap; take it into the
    /// settings once and remove it. Returns true when there was one.
    /// </summary>
    private bool TakeInstallerChoices()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Cometsnap", writable: true);
            if (key?.GetValue("InstallerStartWithWindows") is not int value) return false;
            Settings.StartWithWindows = value != 0;
            key.DeleteValue("InstallerStartWithWindows", throwOnMissingValue: false);
            TrySaveSettings();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Could not read the installer choices", ex);
            return false;
        }
    }

    /// <summary>
    /// Makes the Windows Run entry match the setting, pointing at this exe. At launch it is a quiet
    /// sync that keeps a Task Manager "Disabled" choice; from the menu or the offer it is the user's call.
    /// </summary>
    public void ApplyStartWithWindows(bool userAsked)
    {
        var exe = Environment.ProcessPath ?? "";
        if (exe.Length == 0 || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
        // Portable only ever removes its own entry, never the installed Cometsnap's.
        CaptureTools.SetCometsnapStartsWithWindows(exe, Settings.StartWithWindows, overrideTaskManager: userAsked,
            removeOnlyOwn: Paths.IsPortable);
    }

    /// <summary>
    /// Launching Cometsnap again opens the tray panel of the running one; launching a different
    /// or newer exe makes this one quit so the new one takes over (see Program).
    /// </summary>
    private void ListenForOtherLaunches()
    {
        void Listen(string name, Action action)
        {
            var handle = new EventWaitHandle(false, EventResetMode.AutoReset, name);
            var thread = new Thread(() =>
            {
                while (handle.WaitOne())
                    Dispatcher.BeginInvoke(() =>
                    {
                        try { action(); }
                        catch (Exception ex) { Log.Error($"{name} failed", ex); }
                    });
            }) { IsBackground = true, Name = name };
            thread.Start();
        }
        Listen(Program.ActivateEventName, () =>
        {
            if (_flyout is { IsVisible: false }) _flyout.Toggle(_tray?.GetIconRect());
        });
        Listen(Program.QuitEventName, () =>
        {
            Log.Info("A newer Cometsnap was started: handing over");
            Shutdown();
        });
    }

    private DispatcherTimer? _printScreenGuard;

    /// <summary>
    /// Installed Cometsnap that owns Print Screen keeps Windows' "Use the Print screen key to open
    /// screen capture" switched off. Reinstalling or updating Snipping Tool, a Windows update, or our
    /// own uninstaller can switch it back on, and then Snipping Tool opens whenever the keyboard
    /// hook misses a press. Checked at start, on unlock and every minute (one registry read).
    /// Portable leaves Windows settings alone: the hook alone keeps the key there.
    /// </summary>
    private void KeepSnippingToolOffPrintScreen(bool reregister = true)
    {
        if (Paths.IsPortable || !Settings.TakeOverPrintScreen) return;
        var snipping = CaptureTools.SnippingSetting();
        if (snipping == false) return;
        Log.Info($"Snipping Tool had Print Screen again (setting: {(snipping is null ? "not set, on by default" : "on")}): switching it off");
        if (CaptureTools.DisableSnippingPrintScreen() && reregister && _hotkeys is not null)
            RegisterHotkeys(announce: false); // the backup Print Screen hotkey can register now
    }

    private static bool UsesPrintScreen(string gesture) =>
        gesture.Contains("PrintScreen", StringComparison.OrdinalIgnoreCase) || gesture.Contains("PrtSc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Registers every hotkey. Returns whether the main capture hotkey works.</summary>
    private bool RegisterHotkeys(bool announce)
    {
        _hotkeys!.UnregisterAll();
        _printScreen?.Uninstall();

        // Owning Print Screen with the keyboard hook beats Snipping Tool, OneDrive and friends.
        var hooked = Settings.TakeOverPrintScreen && _printScreen!.Install();
        _failedHotkeys.Clear();
        bool Register(string gesture, Action action)
        {
            bool ok;
            if (hooked && UsesPrintScreen(gesture) && HookCovers(gesture))
            {
                // The hook handles it. Also register it as a normal hotkey: while the hook works it
                // swallows the key and this never fires; if Windows dropped the hook or another app's
                // hook got in first, the press still opens Cometsnap and the hook is put back.
                var printScreen = _printScreen!;
                _hotkeys.TryRegister(gesture, () => { printScreen.ReportBypassed(); action(); });
                ok = true;
            }
            else ok = _hotkeys.TryRegister(gesture, action);
            if (!ok) _failedHotkeys.Add(gesture);
            return ok;
        }

        var main = Register(Settings.CaptureHotkey, Capture.StartRegion);
        var fallback = Register(Settings.CaptureHotkeyFallback, Capture.StartRegion);
        Register(Settings.FullscreenHotkey, Capture.CaptureFullscreen);
        Register(Settings.ActiveWindowHotkey, Capture.CaptureActiveWindow);
        Register(Settings.RecordHotkey, () => Recorder.ToggleRegion(RecordingFormat.Mp4));
        Register(Settings.RecordGifHotkey, () => Recorder.ToggleRegion(RecordingFormat.Gif));
        Register(Settings.ScrollingHotkey, Scrolling.Start);
        Register(Settings.TextHotkey, Capture.StartTextCapture);
        Register(Settings.QrHotkey, Capture.StartQrCapture);
        Register(Settings.ColorHotkey, Capture.StartColorPicker);

        RegionHotkeyText = main ? Settings.CaptureHotkey : fallback ? Settings.CaptureHotkeyFallback : null;
        _menu?.Rebuild();

        if (!main && announce)
        {
            var msg = fallback
                ? L.F("{0} is taken by another app (often Windows' own Snipping Tool). Use {1}, or turn off \"Use the Print screen key to open screen capture\" in Windows Settings > Accessibility > Keyboard and restart Cometsnap.", Settings.CaptureHotkey, Settings.CaptureHotkeyFallback)
                : L.T("No capture hotkey could be registered. Double-click the tray icon to capture.");
            _tray?.ShowBalloon(L.T("Cometsnap is ready"), msg);
        }
        return main;
    }

    /// <summary>The hook handles Print Screen, Ctrl+Print Screen and Alt+Print Screen.</summary>
    private static bool HookCovers(string gesture) =>
        gesture.Replace(" ", "", StringComparison.Ordinal) is var g
        && (g.Equals("PrintScreen", StringComparison.OrdinalIgnoreCase)
            || g.Equals("Ctrl+PrintScreen", StringComparison.OrdinalIgnoreCase)
            || g.Equals("Alt+PrintScreen", StringComparison.OrdinalIgnoreCase)
            || g.Equals("Shift+PrintScreen", StringComparison.OrdinalIgnoreCase)
            || g.Equals("Ctrl+Shift+PrintScreen", StringComparison.OrdinalIgnoreCase)
            || g.Equals("Ctrl+Alt+PrintScreen", StringComparison.OrdinalIgnoreCase));

    /// <summary>Registers the hotkeys again after a change. With a gesture: returns whether that one works.</summary>
    public bool ReapplyHotkeys(string? gesture = null)
    {
        var main = RegisterHotkeys(announce: false);
        return gesture is null ? main : !_failedHotkeys.Contains(gesture);
    }

    /// <summary>Lets keys through while the Settings window records a new shortcut.</summary>
    public void PauseHotkeys()
    {
        _hotkeys?.UnregisterAll();
        _printScreen?.Uninstall();
    }

    // ------------------------------------------------------------------ settings

    /// <summary>The in-app Settings window (one at a time).</summary>
    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private StyleStudioWindow? _styleStudio;

    /// <summary>The Style studio (one at a time): builds the share-ready look with a live preview.</summary>
    public void OpenStyleStudio()
    {
        if (_styleStudio is null)
        {
            _styleStudio = new StyleStudioWindow(this);
            _styleStudio.StyleChanged += () => _settingsWindow?.RefreshStylePreview();
            _styleStudio.Closed += (_, _) => _styleStudio = null;
            _styleStudio.Show();
        }
        if (_styleStudio.WindowState == WindowState.Minimized) _styleStudio.WindowState = WindowState.Normal;
        _styleStudio.Activate();
    }

    private QrMakerWindow? _qrMaker;

    /// <summary>The QR code maker (one at a time).</summary>
    public void OpenQrMaker()
    {
        if (_qrMaker is null)
        {
            _qrMaker = new QrMakerWindow(this);
            _qrMaker.Closed += (_, _) => _qrMaker = null;
            _qrMaker.Show();
        }
        if (_qrMaker.WindowState == WindowState.Minimized) _qrMaker.WindowState = WindowState.Normal;
        _qrMaker.Activate();
    }

    /// <summary>Moves new captures to another folder ("" = the default) and reloads the recent list.</summary>
    public void SetCapturesFolder(string folder)
    {
        Settings.CapturesFolder = string.Equals(folder, Paths.DefaultCapturesDirectory, StringComparison.OrdinalIgnoreCase) ? "" : folder;
        TrySaveSettings();
        var root = CapturesFolder;
        _ = Task.Run(() => Recent.Load(root));
    }

    // ------------------------------------------------------------------ replace the old tool

    /// <summary>"Replace your old screen capture with Cometsnap": first run, or from the tray menu.</summary>
    public void OfferReplace() => OfferReplace(RegionHotkeyText == Settings.CaptureHotkey);

    private void OfferReplace(bool printScreenRegistered, bool justInstalled = false)
    {
        var report = CaptureTools.Detect(printScreenRegistered);
        var window = new ReplaceWindow(report, Settings, justInstalled ? L.F("Cometsnap {0} is installed", Version) : null);
        window.ShowDialog();

        Settings.ReplaceOfferAnswered = true;
        if (window.Choice is { } choice)
        {
            if (choice.DisableSnippingTool) CaptureTools.DisableSnippingPrintScreen();
            foreach (var tool in choice.ToolsToStop)
            {
                if (tool.IsRunning) CaptureTools.Close(tool.Tool);
                CaptureTools.DisableStartup(tool);
            }
            Settings.StartWithWindows = choice.StartWithWindows;
            ApplyStartWithWindows(userAsked: true);
            Settings.TakeOverPrintScreen = true;
            TrySaveSettings();
            var ok = RegisterHotkeys(announce: false);
            _tray?.ShowBalloon(ok ? L.T("Print Screen is now Cometsnap") : L.T("Cometsnap is ready"),
                ok ? L.T("Press Print Screen, click a window or drag a box. That's it.") : L.F("Use {0} to capture.", RegionHotkeyText ?? L.T("the tray icon")));
        }
        else
        {
            TrySaveSettings();
            RegisterHotkeys(announce: true);
            if (justInstalled) _tray?.ShowBalloon(L.F("Cometsnap {0} is installed", Version), L.T("It lives here in the tray. Press Print Screen to capture."));
        }
    }

    // ------------------------------------------------------------------ editor

    public void OpenInEditor(string path)
    {
        var editor = EditorWindow.OpenFile(this, path);
        editor?.Show();
        editor?.Activate();
    }

    /// <summary>Opens a recording (MP4 or GIF) in the trimmer.</summary>
    public void OpenTrimmer(string path)
    {
        var trimmer = Cometsnap.App.Trimming.TrimWindow.Open(this, path);
        trimmer?.Show();
        trimmer?.Activate();
    }

    /// <summary>
    /// Shows the "Copied" card for a finished recording. False when the card is turned off
    /// (the caller then shows a notification instead).
    /// </summary>
    public bool ShowRecordingCard(string path, System.Windows.Media.Imaging.BitmapSource? poster, string detail, bool copied)
    {
        if (!Settings.ShowEditCard || _card is null) return false;
        _card.ShowForRecording(path, poster, detail, copied);
        return true;
    }

    public void OpenInEditor(System.Windows.Media.Imaging.BitmapSource image, AnnotationDocument doc)
    {
        var editor = new EditorWindow(this, image, doc, null);
        editor.Show();
        editor.Activate();
    }

    private void OnCaptureTaken(System.Windows.Media.Imaging.BitmapSource image, Cometsnap.Core.Geometry.PixelRect from)
    {
        if (Settings.PlaySounds) _sounds?.Snap();
        if (Settings.ShowEditCard)
        {
            // ✨ has nothing to add when both the copy and the file are styled already.
            var canStyle = Settings.StylePerShot && !(Settings.StyleOnCopy && Settings.StyleOnExport);
            _card?.ShowFor(image, Settings.CopyToClipboardOnCapture, Capture.LastRawCapture, canStyle);
            if (Settings.DetectQrCodes) _ = SpotQrAsync(image, Capture.LastRawCapture ?? image);
        }
        LaunchComet(new Point(from.CenterX, from.CenterY), image);
        // Counting (and any celebration) waits until the capture is fully done.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, CountSnap);
    }

    // ------------------------------------------------------------------ share-ready style

    /// <summary>
    /// The ✨ Style button of the Copied card: styles this one capture, puts it on the clipboard
    /// and saves it beside the original ("name-styled.png"), which stays untouched.
    /// </summary>
    public async Task StyleOneShotAsync(string? path, System.Windows.Media.Imaging.BitmapSource raw)
    {
        try
        {
            var settings = Settings;
            var styled = await Task.Run(() => SnapStyler.Apply(raw, settings));
            var copied = ClipboardService.SetImage(styled);
            string? styledPath = null;
            if (path is not null)
            {
                if (settings.StyleOnExport) styledPath = path; // the saved file is styled already
                else
                {
                    styledPath = StyledFiles.StyledPath(path);
                    var target = styledPath;
                    await Task.Run(() => CaptureStore.SaveImage(styled, target));
                    Capture.AnnounceSaved(target, styled);
                }
            }
            _card?.ShowStyled(raw, styled, styledPath, copied);
            if (!Settings.ShowEditCard) Notify(L.T("Styled capture copied"), styledPath is null ? "" : Path.GetFileName(styledPath));
        }
        catch (Exception ex)
        {
            Log.Error("Styling one capture failed", ex);
            Notify(L.T("Could not style the capture"), ex.Message);
        }
    }

    // ------------------------------------------------------------------ copy text (OCR)

    private bool _reading;
    private bool _triedOneOcrCopy;

    /// <summary>Cometsnap's own copy of Snipping Tool's OneOCR files (Snipping Tool's folder is locked).</summary>
    public string OneOcrCopyFolder => Path.Combine(Paths.DataDirectory, "OneOCR");

    /// <summary>Where OneOCR's files are, when the user picked OneOCR and the files are there; else null (Windows' OCR).</summary>
    public string? OneOcrFolderInUse()
    {
        if (!Settings.UseOneOcr) return null;
        var folder = OneOcr.FindFolder(Settings.OneOcrFolder, OneOcrCopyFolder);
        if (folder is null && !_triedOneOcrCopy)
        {
            // Picked OneOCR but its files are gone: copy them again from Snipping Tool for next time.
            _triedOneOcrCopy = true;
            Log.Info("OneOCR: files not found, Windows' OCR reads this one");
            _ = OneOcr.CopyFromSnippingToolAsync(OneOcrCopyFolder).ContinueWith(
                t => Log.Info($"OneOCR: copy from Snipping Tool: {(t.IsFaulted ? t.Exception?.GetBaseException().Message : t.Result.ToString())}"),
                TaskScheduler.Default);
        }
        return folder;
    }

    /// <summary>
    /// Reads the text in an image (Windows' own OCR, or Snipping Tool's OneOCR when picked) and puts it on the clipboard. The Copied
    /// card shows what was found; a click on it opens the text to pick just a part.
    /// </summary>
    public async Task<OcrOutcome?> CopyTextAsync(System.Windows.Media.Imaging.BitmapSource image, Cometsnap.Core.Geometry.PixelRect? from)
    {
        if (_reading) return null;
        _reading = true;
        try
        {
            var sw = Stopwatch.StartNew();
            if (Settings.ShowEditCard) _card?.ShowReading(image);
            var oneOcr = OneOcrFolderInUse();
            Log.Info($"Copy text: engine setting = {Settings.OcrEngine}, OneOCR folder = {oneOcr ?? "(none)"}, image {image.PixelWidth}x{image.PixelHeight}");
            var outcome = await OcrService.RecognizeAsync(image, oneOcr);
            // Picked OneOCR: say which engine really read it, so a quiet fallback is visible.
            string? engine = !Settings.UseOneOcr ? null
                : outcome.Language == "OneOCR" ? "OneOCR"
                : L.T("Windows OCR (OneOCR didn't run)");
            if (Settings.UseOneOcr && outcome.Language != "OneOCR")
                Log.Info($"OneOCR did not read this one: {(oneOcr is null ? "files not found" : OneOcr.LastProblem ?? "unknown")}");
            Log.Info($"OCR: {outcome.Lines} lines, {outcome.Text.Length} chars in {sw.ElapsedMilliseconds} ms ({outcome.Language})");
            if (outcome.EngineMissing)
            {
                _card?.Hide();
                Notify(L.T("Text recognition is not installed"), L.T("Add a language with \"Optical character recognition\" in Windows Settings > Time & language > Language & region, then try again."));
                return outcome;
            }
            if (outcome.Found && !ClipboardService.SetText(outcome.Text))
                Log.Error("Could not copy the text to the clipboard");
            if (Settings.ShowEditCard && _card is not null) _card.ShowText(image, outcome.Text, outcome.Lines, engine);
            else if (outcome.Found) Notify(engine is null ? L.T("Text copied") : $"{L.T("Text copied")} · {engine}", Preview(outcome.Text));
            else Notify(L.T("No text found"), L.T("Try a bigger area, or zoom in on small text."));
            if (outcome.Found && from is { } rect) LaunchComet(new Point(rect.CenterX, rect.CenterY));
            return outcome;
        }
        catch (Exception ex)
        {
            Log.Error("Text recognition failed", ex);
            _card?.Hide();
            Notify(L.T("Could not read the text"), ex.Message);
            return null;
        }
        finally
        {
            _reading = false;
        }
    }

    // ------------------------------------------------------------------ scan a QR code

    /// <summary>
    /// Looks for a QR code (or barcode) in the selected area, offline, and copies what it holds.
    /// A web link is shown with an "Open link" button but never opened on its own.
    /// </summary>
    public async Task ScanCodeAsync(System.Windows.Media.Imaging.BitmapSource image, Cometsnap.Core.Geometry.PixelRect? from)
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var sw = Stopwatch.StartNew();
            if (Settings.ShowEditCard) _card?.ShowScanning(image);
            var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(image, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
            var pixels = new byte[stride * h];
            bgra.CopyPixels(pixels, stride, 0);
            var codes = await Task.Run(() => Cometsnap.Core.Scanning.CodeScanner.Scan(pixels, w, h, stride));
            Log.Info($"QR scan: {codes.Count} code(s) in {sw.ElapsedMilliseconds} ms");
            var first = codes.FirstOrDefault();
            string? text = codes.Count == 0 ? null : string.Join("\n", codes.Select(c => c.Text));
            if (text is not null && !ClipboardService.SetText(text)) Log.Error("Could not copy the code to the clipboard");
            var link = Cometsnap.Core.Scanning.CodeScanner.LinkOf(first?.Text);
            if (Settings.ShowEditCard && _card is not null) _card.ShowCode(image, text, first?.Format, link);
            else if (text is not null) Notify(L.T("QR code copied"), Preview(text));
            else Notify(L.T("No QR code found"), L.T("Select just the code, a bit bigger"));
            if (text is not null && from is { } rect) LaunchComet(new Point(rect.CenterX, rect.CenterY));
        }
        catch (Exception ex)
        {
            Log.Error("QR scan failed", ex);
            _card?.Hide();
            Notify(L.T("Could not scan the code"), ex.Message);
        }
        finally
        {
            _reading = false;
        }
    }

    /// <summary>
    /// After a normal capture (already copied and saved): looks for a QR code in the background.
    /// When there is one, the Copied card offers its content; the screenshot stays on the clipboard.
    /// </summary>
    private async Task SpotQrAsync(System.Windows.Media.Imaging.BitmapSource shown, System.Windows.Media.Imaging.BitmapSource raw)
    {
        try
        {
            // Let the card, the comet and the save go first: capture stays instant.
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var sw = Stopwatch.StartNew();
            var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(raw, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
            var pixels = new byte[stride * h];
            bgra.CopyPixels(pixels, stride, 0);
            var code = await Task.Run(() => Cometsnap.Core.Scanning.CodeScanner.FindQr(pixels, w, h, stride));
            if (code is null) return;
            Log.Info($"QR spotted in a capture in {sw.ElapsedMilliseconds} ms");
            _card?.OfferCode(shown, code.Text, Cometsnap.Core.Scanning.CodeScanner.LinkOf(code.Text));
        }
        catch (Exception ex)
        {
            Log.Error("Looking for a QR code failed", ex);
        }
    }

    /// <summary>Opens a scanned web link in the default browser, only after the user clicked it.</summary>
    public void OpenLink(string link)
    {
        if (Cometsnap.Core.Scanning.CodeScanner.LinkOf(link) is not { } safe) return;
        try { Process.Start(new ProcessStartInfo(safe) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error("Could not open the link", ex); }
    }

    private static string Preview(string text)
    {
        var first = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return first.Length > 80 ? first[..80] + "…" : first;
    }

    // ------------------------------------------------------------------ playful touches

    /// <summary>Counts a snap; round numbers and the first snap of a month get a tiny celebration.</summary>
    private void CountSnap()
    {
        var happened = SnapMilestones.Record(Settings, DateTime.Now);
        TrySaveSettings();
        if (!Settings.Celebrations || !Settings.Playful) return;

        var delay = TimeSpan.FromMilliseconds(900); // after the comet has landed
        if (happened.FinishedMonth is { } month)
        {
            var name = new DateTime(month.Year, month.Month, 1).ToString("MMMM yyyy", L.Culture);
            Celebrate(delay, 14, month.Count == 1 ? L.T("You captured 1 snap") : L.F("You captured {0:N0} snaps", month.Count),
                L.F("in {0}. New month, new snaps!", name));
            delay += TimeSpan.FromSeconds(3.4);
        }
        if (happened.Milestone is { } n)
            Celebrate(delay, 22, "✦ " + L.F("{0:N0}th snap!", n), L.T("Thanks for snapping with Cometsnap."));
    }

    /// <summary>A small meteor shower above the corner where the Copied card sits.</summary>
    private void Celebrate(TimeSpan after, int meteors, string title, string subtitle)
    {
        var timer = new DispatcherTimer { Interval = after };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var work = SystemParameters.WorkArea;
            var area = new Rect(work.Right - 392, Math.Max(work.Top, work.Bottom - 250 - 112), 380, 250);
            MeteorShower.Play(area, meteors, TimeSpan.FromSeconds(3), title, subtitle);
        };
        timer.Start();
    }

    /// <summary>↑ ↑ ↓ ↓ ← → ← → B A in the tray panel.</summary>
    public void MeteorShowerEasterEgg()
    {
        if (!Settings.Playful) return;
        Log.Info("Konami code: meteor shower");
        MeteorShower.Play(SystemParameters.WorkArea, 70, TimeSpan.FromSeconds(3.6), "☄ " + L.T("METEOR SHOWER") + " ☄", L.T("You found the secret. Make a wish!"), captionAtBottom: false);
    }

    /// <summary>First run with milestones: start from the snaps already in the captures folder.</summary>
    private void SeedSnapCount()
    {
        var folder = CapturesFolder;
        _ = Task.Run(() =>
        {
            var times = new List<DateTime>();
            try
            {
                if (Directory.Exists(folder))
                    foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(MediaKinds.IsImage))
                        times.Add(File.GetLastWriteTime(f));
            }
            catch (Exception ex)
            {
                Log.Error("Could not count existing snaps", ex);
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                SnapMilestones.Seed(Settings, times, DateTime.Now);
                TrySaveSettings();
            });
        });
    }

    /// <summary>Switches the app language now: menus, the tray panel and the Copied card are rebuilt.</summary>
    public void SetLanguage(string code)
    {
        Settings.Language = code;
        TrySaveSettings();
        L.Use(code);
        Log.Info($"Language switched to {L.Language}");
        RebuildShell();
    }

    /// <summary>
    /// Minimal mode on or off, right away: plain colors, fonts and wording, no animations or
    /// celebrations, and the neon outline as the tray icon. Open editors keep their look until closed.
    /// </summary>
    public void SetMinimalMode(bool on)
    {
        if (Settings.MinimalMode == on) return;
        Settings.MinimalMode = on;
        TrySaveSettings();
        UseMinimalLook(on);
        Log.Info(on ? "Minimal mode on" : "Minimal mode off");
        RebuildShell();
        ApplySeason();
    }

    private static void UseMinimalLook(bool on)
    {
        L.Plain = on;
        Theme.SpaceTheme.Minimal = on;
        AnnotationDocument.PlainSteps = on;
    }

    /// <summary>Rebuilds the tray panel, the Copied card and the menu (after a language or look change).</summary>
    private void RebuildShell()
    {
        if (_flyout is not null && _tray is not null)
        {
            _flyout.Close();
            _flyout = new TrayFlyout(this, Recent, Thumbnails);
            _flyout.Prewarm();
            _flyout.SetSeason(_season);
        }
        if (_card is not null)
        {
            _card.Close();
            _card = NewEditCard();
        }
        _menu?.Rebuild();
    }

    private EditCard NewEditCard()
    {
        var card = new EditCard();
        card.EditRequested += (path, image) =>
        {
            if (path is not null) OpenInEditor(path);
            else OpenInEditor(image, new AnnotationDocument());
        };
        card.TrimRequested += OpenTrimmer;
        card.TextRequested += image => _ = CopyTextAsync(image, null);
        card.StyleRequested += (path, raw) => _ = StyleOneShotAsync(path, raw);
        card.OpenLinkRequested += OpenLink;
        card.CopyCodeRequested += text => { if (!ClipboardService.SetText(text)) Log.Error("Could not copy the QR code"); };
        return card;
    }

    /// <summary>Snowy comet in December, pumpkin comet at Halloween (tray icon and panel header).</summary>
    public void ApplySeason()
    {
        var season = Settings.SeasonalSkins && Settings.Playful ? Seasons.For(DateTime.Now) : Season.None;
        if (season == _season && Settings.MinimalMode == _neonTray) return;
        _season = season;
        _neonTray = Settings.MinimalMode;
        var size = Math.Max(16, Win32.GetSystemMetrics(49 /* SM_CXSMICON */));
        // Minimal mode: the comet as a small neon outline. Otherwise the logo (or its seasonal look).
        _tray?.SetSeasonIcon(_neonTray ? NeonComet.CreateTrayIcon(size) : SeasonalArt.CreateTrayIcon(season, size));
        _flyout?.SetSeason(season);
    }

    /// <summary>Sends the comet from a screen point (physical pixels) into the tray, carrying the capture.</summary>
    public void LaunchComet(Point start, System.Windows.Media.Imaging.BitmapSource? image = null)
    {
        if (!Settings.ShowCometAnimation || !Settings.Playful || _comet is null || _tray is null) return;
        Point end;
        if (_tray.GetIconRect() is { } icon)
        {
            end = new Point((icon.Left + icon.Right) / 2.0, (icon.Top + icon.Bottom) / 2.0);
        }
        else
        {
            var cx = (int)start.X;
            var cy = (int)start.Y;
            var work = Win32.GetWorkArea(cx, cy, out _, out _) ?? default;
            end = new Point(work.Right - 40, work.Bottom - 10);
        }
        _comet.Launch(start, end, image);
    }

    /// <summary>The daily update check and the "Cometsnap X is here" card.</summary>
    public Cometsnap.App.Updates.UpdateService Updates { get; private set; } = null!;

    public static string Version =>
        typeof(CometApp).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>A Windows notification from the tray icon.</summary>
    public void Notify(string title, string text) => _tray?.ShowBalloon(title, text);

    /// <summary>Shows a status in the tray tooltip (null restores the default).</summary>
    public void SetTrayStatus(string? text)
    {
        if (_tray is not null) _tray.Tooltip = text ?? "Cometsnap";
    }

    private void ShowTrayMenu()
    {
        if (_host is null || _menu is null) return;
        // The menu only closes on outside clicks when our process owns the foreground.
        Win32.SetForegroundWindow(_host.Handle);
        _menu.Rebuild();
        _menu.Open();
    }

    public void OpenCapturesFolder()
    {
        Directory.CreateDirectory(CapturesFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{CapturesFolder}\"") { UseShellExecute = true });
    }

    /// <summary>Portable: the CometsnapData folder beside the exe.</summary>
    public void OpenDataFolder()
    {
        Directory.CreateDirectory(Paths.DataDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Paths.DataDirectory}\"") { UseShellExecute = true });
    }

    public void OpenSettingsFile()
    {
        TrySaveSettings();
        Process.Start(new ProcessStartInfo(Paths.SettingsFile) { UseShellExecute = true });
    }

    public void TrySaveSettings()
    {
        try { Settings.Save(Paths.SettingsFile); }
        catch (Exception ex) { Log.Error("Could not save settings", ex); }
    }

    public void Quit() => Shutdown();

    protected override void OnExit(ExitEventArgs e)
    {
        Recorder?.Dispose(); // finishes a running recording so the file is not lost
        _hotkeys?.Dispose();
        _printScreen?.Dispose();
        _sounds?.Dispose();
        _tray?.Dispose();
        _host?.Dispose();
        Log.Info("Cometsnap exiting");
        if (Paths?.IsPortable == true)
        {
            Paths.ClearTemp();
            Program.ForgetInstance();
        }
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled exception", e.Exception);
        e.Handled = true; // a screenshot tool should never vanish from the tray
    }
}
