using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.Text;

namespace Cometsnap.App.Services;

/// <summary>
/// OneOCR: the text recognition engine inside Windows 11's Snipping Tool. It reads handwriting and
/// tricky text better than Windows' classic OCR. Cometsnap never ships Microsoft's files: it uses
/// the copy the user already has (Snipping Tool's own folder is locked, so we copy the three files
/// into Cometsnap's data folder, or the user points us to a folder that holds them).
///
/// How to call oneocr.dll was worked out by the community: b1tg/win11-oneocr found it,
/// AuroraWright/oneocr and wangfu91/oneocr-rs (MIT) documented the calls. This is our own C# take
/// on those calls. See THIRD-PARTY-NOTICES.txt.
/// </summary>
public static unsafe class OneOcr
{
    /// <summary>The three files the engine needs, all in one folder.</summary>
    public static readonly string[] Files = { "oneocr.dll", "oneocr.onemodel", "onnxruntime.dll" };

    /// <summary>Snipping Tool's package (Microsoft.ScreenSketch); the engine sits in its "SnippingTool" subfolder.</summary>
    private const string SnippingToolFamily = "Microsoft.ScreenSketch_8wekyb3d8bbwe";

    /// <summary>The key that opens the model file (public, the same one every community wrapper uses).</summary>
    private const string ModelKey = "kj)TGtrK>f]b[Piow.gU+nC@s\"\"\"\"\"\"4";

    /// <summary>The engine takes images from 50 to 10000 pixels on each side.</summary>
    public const int MinSide = 50, MaxSide = 10000;

    /// <summary>The model takes a lot of memory: let it go when Copy text has not been used for a while.</summary>
    private static readonly TimeSpan KeepLoaded = TimeSpan.FromMinutes(3);

    private static readonly object Gate = new();
    private static string? _loadedFrom;
    private static bool _loadFailed;
    private static IntPtr _initOptions, _pipeline, _processOptions;
    private static Timer? _idle;

    /// <summary>Why OneOCR did not read the last image (null when it did). Shown in Settings.</summary>
    public static string? LastProblem { get; private set; }

    // ------------------------------------------------------------------ finding the files

    /// <summary>True when the folder holds all three files.</summary>
    public static bool HasFiles(string? folder) =>
        !string.IsNullOrWhiteSpace(folder) && Files.All(f => File.Exists(Path.Combine(folder, f)));

    /// <summary>Where the engine is: the folder the user chose, else Cometsnap's own copy. Null when neither has it.</summary>
    public static string? FindFolder(string? chosen, string ownCopy) =>
        HasFiles(chosen) ? chosen : HasFiles(ownCopy) ? ownCopy : null;

    /// <summary>
    /// Snipping Tool's engine folder (inside the locked WindowsApps folder), or null when it is not installed.
    /// Looks in every installed Snipping Tool package, newest first: first its "SnippingTool" subfolder, then
    /// anywhere in the package (a few levels deep), because the files have moved between versions. Every
    /// place it looks goes to the log, so a "not found" can be checked by hand.
    /// </summary>
    public static string? SnippingToolFolder()
    {
        var roots = new List<string>();
        try
        {
            foreach (var (version, path) in Cometsnap.Core.Native.PackagePaths.ForFamily(SnippingToolFamily))
            {
                Log.Info($"OneOCR: Snipping Tool package {version} at {path}");
                roots.Add(path);
            }
        }
        catch (Exception ex)
        {
            Log.Info($"OneOCR: could not look up Snipping Tool ({ex.Message})");
        }
        if (roots.Count == 0)
        {
            Log.Info($"OneOCR: Windows lists no {SnippingToolFamily} package for this user");
            // Second way: the WindowsApps folder itself (often not listable without admin rights).
            try
            {
                var apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
                foreach (var dir in Directory.EnumerateDirectories(apps, "Microsoft.ScreenSketch_*_8wekyb3d8bbwe")
                             .OrderByDescending(d => Cometsnap.Core.Native.PackagePaths.VersionOf(Path.GetFileName(d))))
                {
                    Log.Info($"OneOCR: found {dir} in WindowsApps");
                    roots.Add(dir);
                }
            }
            catch (Exception ex)
            {
                Log.Info($"OneOCR: WindowsApps folder not listable ({ex.GetType().Name})");
            }
        }

        foreach (var root in roots)
        {
            foreach (var folder in CandidateFolders(root))
            {
                var missing = Files.Where(f => !SafeExists(Path.Combine(folder, f))).ToArray();
                Log.Info(missing.Length == 0
                    ? $"OneOCR: {folder} has the 3 files"
                    : $"OneOCR: {folder} is missing {string.Join(", ", missing)}");
                if (missing.Length == 0) return folder;
            }
        }
        Log.Info("OneOCR: no Snipping Tool with the engine found");
        return null;
    }

    /// <summary>The package's "SnippingTool" folder, the package root, then every folder (up to 3 levels) holding oneocr.dll.</summary>
    private static IEnumerable<string> CandidateFolders(string root)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in new[] { Path.Combine(root, "SnippingTool"), root })
            if (Directory.Exists(f) && seen.Add(f)) yield return f;

        var found = new List<string>();
        try
        {
            var queue = new Queue<(string Dir, int Depth)>();
            queue.Enqueue((root, 0));
            while (queue.Count > 0)
            {
                var (dir, depth) = queue.Dequeue();
                if (SafeExists(Path.Combine(dir, "oneocr.dll"))) found.Add(dir);
                if (depth >= 3) continue;
                string[] subs;
                try { subs = Directory.GetDirectories(dir); }
                catch (Exception ex) { Log.Info($"OneOCR: could not list {dir} ({ex.GetType().Name})"); continue; }
                foreach (var sub in subs) queue.Enqueue((sub, depth + 1));
            }
        }
        catch (Exception ex)
        {
            Log.Info($"OneOCR: searching {root} failed ({ex.Message})");
        }
        if (found.Count == 0) Log.Info($"OneOCR: no oneocr.dll anywhere in {root}");
        foreach (var f in found)
            if (seen.Add(f)) yield return f;
    }

    private static bool SafeExists(string file)
    {
        try { return File.Exists(file); } catch { return false; }
    }

    public enum CopyResult { Copied, NoSnippingTool, Denied, Failed }

    /// <summary>Copies the three files from Snipping Tool into <paramref name="destination"/>.</summary>
    public static Task<CopyResult> CopyFromSnippingToolAsync(string destination) => Task.Run(() =>
    {
        var source = SnippingToolFolder();
        if (source is null) return CopyResult.NoSnippingTool;
        try
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Files)
            {
                var target = Path.Combine(destination, file);
                var part = target + ".part";
                File.Copy(Path.Combine(source, file), part, overwrite: true);
                lock (Gate)
                {
                    // Already loaded from here: the old files are in use and stay until Cometsnap restarts.
                    if (string.Equals(_loadedFrom, destination, StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                    {
                        File.Delete(part);
                        continue;
                    }
                    File.Move(part, target, overwrite: true);
                }
            }
            Log.Info($"OneOCR: copied from {source}");
            return CopyResult.Copied;
        }
        catch (UnauthorizedAccessException ex)
        {
            Log.Error("OneOCR: Snipping Tool's folder could not be read", ex);
            return CopyResult.Denied;
        }
        catch (Exception ex)
        {
            Log.Error("OneOCR: copying from Snipping Tool failed", ex);
            return CopyResult.Failed;
        }
    });

    // ------------------------------------------------------------------ reading text

    /// <summary>
    /// Reads one image (BGRA, top-down, no padding between rows) and returns its lines, or null when
    /// the engine could not be loaded or failed: the caller then uses Windows' OCR instead.
    /// </summary>
    public static List<RecognizedLine>? Recognize(byte[] bgra, int width, int height, string folder)
    {
        if (width > MaxSide || height > MaxSide) return null;
        lock (Gate)
        {
            if (!EnsurePipeline(folder)) return null;
            try
            {
                // Too small for the engine: put the image on a canvas of its own background color.
                int w = Math.Max(width, MinSide), h = Math.Max(height, MinSide);
                var pixels = w == width && h == height ? bgra : Pad(bgra, width, height, w, h);
                fixed (byte* data = pixels)
                {
                    var image = new RawImage { Type = 3, Width = w, Height = h, Step = w * 4L, Data = (IntPtr)data };
                    IntPtr result;
                    var code = _run(_pipeline, &image, _processOptions, &result);
                    if (code != 0) { LastProblem = $"the engine answered code {code}"; Log.Info($"OneOCR: reading failed (code {code})"); return null; }
                    LastProblem = null;
                    try
                    {
                        var lines = Lines(result);
                        Log.Info($"OneOCR: read {lines.Count} lines from {w}x{h}");
                        return lines;
                    }
                    finally { _releaseResult(result); }
                }
            }
            catch (Exception ex)
            {
                Log.Error("OneOCR: reading failed", ex);
                LastProblem = ex.Message;
                return null;
            }
            finally
            {
                (_idle ??= new Timer(_ => Unload())).Change(KeepLoaded, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private static List<RecognizedLine> Lines(IntPtr result)
    {
        var lines = new List<RecognizedLine>();
        long count;
        if (_lineCount(result, &count) != 0) return lines;
        for (long i = 0; i < count; i++)
        {
            IntPtr line;
            if (_line(result, i, &line) != 0 || line == IntPtr.Zero) continue;
            byte* text;
            if (_lineContent(line, &text) != 0 || text == null) continue;
            var content = Marshal.PtrToStringUTF8((IntPtr)text) ?? "";
            if (content.Length == 0) continue;
            BBox* box;
            if (_lineBox(line, &box) != 0 || box == null)
            {
                lines.Add(new RecognizedLine(content, 0, lines.Count * 20, 16));
                continue;
            }
            var top = Math.Min(Math.Min(box->Y1, box->Y2), Math.Min(box->Y3, box->Y4));
            var bottom = Math.Max(Math.Max(box->Y1, box->Y2), Math.Max(box->Y3, box->Y4));
            var left = Math.Min(Math.Min(box->X1, box->X2), Math.Min(box->X3, box->X4));
            lines.Add(new RecognizedLine(content, left, top, bottom - top));
        }
        return lines;
    }

    private static byte[] Pad(byte[] bgra, int width, int height, int w, int h)
    {
        var padded = new byte[w * 4 * h];
        uint fill = bgra.Length >= 4 ? BitConverter.ToUInt32(bgra, 0) | 0xFF000000 : 0xFFFFFFFF;
        MemoryMarshal.Cast<byte, uint>(padded.AsSpan()).Fill(fill);
        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(bgra, y * width * 4, padded, y * w * 4, width * 4);
        return padded;
    }

    // ------------------------------------------------------------------ loading the engine

    private static bool EnsurePipeline(string folder)
    {
        if (_pipeline != IntPtr.Zero) return true;
        if (_loadFailed) { LastProblem ??= "the engine could not start (restart Cometsnap to try again)"; return false; }
        try
        {
            if (_loadedFrom is null)
            {
                // onnxruntime.dll first, by full path, so oneocr.dll uses this one and not another copy on the PC.
                Log.Info($"OneOCR: loading {Path.Combine(folder, "onnxruntime.dll")} ({new FileInfo(Path.Combine(folder, "onnxruntime.dll")).Length:N0} bytes, {(Environment.Is64BitProcess ? "64-bit" : "32-bit")} {RuntimeInformation.ProcessArchitecture})");
                NativeLibrary.Load(Path.Combine(folder, "onnxruntime.dll"));
                Log.Info($"OneOCR: loading {Path.Combine(folder, "oneocr.dll")} ({new FileInfo(Path.Combine(folder, "oneocr.dll")).Length:N0} bytes)");
                var dll = NativeLibrary.Load(Path.Combine(folder, "oneocr.dll"));
                Bind(dll);
                Log.Info("OneOCR: all 14 functions found");
                _loadedFrom = folder;
                Log.Info($"OneOCR: engine loaded from {folder}");
            }
            else if (!string.Equals(_loadedFrom, folder, StringComparison.OrdinalIgnoreCase))
            {
                Log.Info($"OneOCR: still using {_loadedFrom} (a new folder is used after a restart)");
            }

            IntPtr init, pipeline, process;
            Log.Info("OneOCR: creating the pipeline (loads the model)");
            Check(_createInit(&init), "init options");
            _initOptions = init;
            Check(_setDelayLoad(init, 0), "model loading");
            var model = Encoding.UTF8.GetBytes(Ascii(Path.Combine(_loadedFrom, "oneocr.onemodel")) + "\0");
            var key = Encoding.ASCII.GetBytes(ModelKey + "\0");
            fixed (byte* m = model, k = key)
                Check(_createPipeline(m, k, init, &pipeline), "pipeline");
            _pipeline = pipeline;
            Check(_createProcess(&process), "process options");
            _processOptions = process;
            Check(_setMaxLines(process, 1000), "line count");
            Log.Info("OneOCR: ready");
            return true;
        }
        catch (Exception ex)
        {
            // A Snipping Tool version we can't talk to, a missing file, an x64/ARM64 mix-up... Windows' OCR takes over.
            Log.Error("OneOCR: the engine could not start", ex);
            LastProblem = ex.Message;
            ReleaseHandles();
            if (_loadedFrom is null || ex is EntryPointNotFoundException) _loadFailed = true;
            return false;
        }
    }

    /// <summary>The model file path, in 8.3 form when it has letters the engine may not read (like "Éric").</summary>
    private static string Ascii(string path)
    {
        if (path.All(c => c < 128)) return path;
        var buffer = new StringBuilder(1024);
        return GetShortPathNameW(path, buffer, buffer.Capacity) is > 0 and < 1024 ? buffer.ToString() : path;
    }

    private static void Check(int code, string what)
    {
        if (code != 0) throw new InvalidOperationException($"OneOCR {what} failed (code {code})");
    }

    private static void Unload()
    {
        lock (Gate)
        {
            if (_pipeline == IntPtr.Zero) return;
            ReleaseHandles();
            Log.Info("OneOCR: model released (idle)");
        }
    }

    private static void ReleaseHandles()
    {
        try
        {
            if (_processOptions != IntPtr.Zero) _releaseProcess(_processOptions);
            if (_pipeline != IntPtr.Zero) _releasePipeline(_pipeline);
            if (_initOptions != IntPtr.Zero) _releaseInit(_initOptions);
        }
        catch (Exception ex)
        {
            Log.Error("OneOCR: release failed", ex);
        }
        _processOptions = _pipeline = _initOptions = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct RawImage
    {
        public int Type, Width, Height, Reserved;
        public long Step;
        public IntPtr Data;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BBox
    {
        public float X1, Y1, X2, Y2, X3, Y3, X4, Y4;
    }

    private static delegate* unmanaged<IntPtr*, int> _createInit;
    private static delegate* unmanaged<IntPtr, byte, int> _setDelayLoad;
    private static delegate* unmanaged<byte*, byte*, IntPtr, IntPtr*, int> _createPipeline;
    private static delegate* unmanaged<IntPtr*, int> _createProcess;
    private static delegate* unmanaged<IntPtr, long, int> _setMaxLines;
    private static delegate* unmanaged<IntPtr, RawImage*, IntPtr, IntPtr*, int> _run;
    private static delegate* unmanaged<IntPtr, long*, int> _lineCount;
    private static delegate* unmanaged<IntPtr, long, IntPtr*, int> _line;
    private static delegate* unmanaged<IntPtr, byte**, int> _lineContent;
    private static delegate* unmanaged<IntPtr, BBox**, int> _lineBox;
    private static delegate* unmanaged<IntPtr, void> _releaseResult;
    private static delegate* unmanaged<IntPtr, void> _releaseInit;
    private static delegate* unmanaged<IntPtr, void> _releasePipeline;
    private static delegate* unmanaged<IntPtr, void> _releaseProcess;

    private static void Bind(IntPtr dll)
    {
        IntPtr F(string name) => NativeLibrary.GetExport(dll, name);
        _createInit = (delegate* unmanaged<IntPtr*, int>)F("CreateOcrInitOptions");
        _setDelayLoad = (delegate* unmanaged<IntPtr, byte, int>)F("OcrInitOptionsSetUseModelDelayLoad");
        _createPipeline = (delegate* unmanaged<byte*, byte*, IntPtr, IntPtr*, int>)F("CreateOcrPipeline");
        _createProcess = (delegate* unmanaged<IntPtr*, int>)F("CreateOcrProcessOptions");
        _setMaxLines = (delegate* unmanaged<IntPtr, long, int>)F("OcrProcessOptionsSetMaxRecognitionLineCount");
        _run = (delegate* unmanaged<IntPtr, RawImage*, IntPtr, IntPtr*, int>)F("RunOcrPipeline");
        _lineCount = (delegate* unmanaged<IntPtr, long*, int>)F("GetOcrLineCount");
        _line = (delegate* unmanaged<IntPtr, long, IntPtr*, int>)F("GetOcrLine");
        _lineContent = (delegate* unmanaged<IntPtr, byte**, int>)F("GetOcrLineContent");
        _lineBox = (delegate* unmanaged<IntPtr, BBox**, int>)F("GetOcrLineBoundingBox");
        _releaseResult = (delegate* unmanaged<IntPtr, void>)F("ReleaseOcrResult");
        _releaseInit = (delegate* unmanaged<IntPtr, void>)F("ReleaseOcrInitOptions");
        _releasePipeline = (delegate* unmanaged<IntPtr, void>)F("ReleaseOcrPipeline");
        _releaseProcess = (delegate* unmanaged<IntPtr, void>)F("ReleaseOcrProcessOptions");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetShortPathNameW(string longPath, StringBuilder shortPath, int size);
}
