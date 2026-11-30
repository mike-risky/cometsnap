using System.IO;

namespace Cometsnap.Core.Storage;

/// <summary>
/// Resolves where Cometsnap keeps its settings, captures and caches.
/// Portable Cometsnap (the Cometsnap-x64.exe / -arm64.exe download, or any exe with a
/// <c>portable.txt</c> beside it) keeps everything in a <c>CometsnapData</c> folder next to the exe:
/// settings, captures, logs, thumbnails and temporary files. Delete the folder and it is all gone.
/// The installed Cometsnap uses the usual user folders (AppData and Pictures).
/// </summary>
public sealed class AppPaths
{
    public const string PortableMarker = "portable.txt";
    public const string PortableFolderName = "CometsnapData";

    public bool IsPortable { get; }
    public string ExeDirectory { get; }
    public string DataDirectory { get; }
    public string DefaultCapturesDirectory { get; }
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public string ThumbnailCacheDirectory => Path.Combine(DataDirectory, "thumbs");
    public string LogFile => Path.Combine(DataDirectory, "cometsnap.log");

    /// <summary>Where the installed Cometsnap keeps its settings (portable reads it once to take your settings along).</summary>
    public string UserSettingsFile { get; }

    /// <summary>Short-lived files (QR codes dragged out, downloaded updates). Portable: inside its own folder.</summary>
    public string TempDirectory { get; }

    /// <param name="portableBuild">True in the portable download: portable without needing portable.txt.</param>
    public AppPaths(string exeDirectory, string appDataRoot, string picturesRoot, bool portableBuild = false, string? tempRoot = null)
    {
        ExeDirectory = exeDirectory;
        IsPortable = portableBuild || File.Exists(Path.Combine(exeDirectory, PortableMarker));
        UserSettingsFile = Path.Combine(appDataRoot, "Cometsnap", "settings.json");

        if (IsPortable)
        {
            DataDirectory = Path.Combine(exeDirectory, PortableFolderName);
            // Older portable.txt setups kept captures in a "Captures" folder beside the exe: keep using it.
            var besideExe = Path.Combine(exeDirectory, "Captures");
            DefaultCapturesDirectory = Directory.Exists(besideExe) ? besideExe : Path.Combine(DataDirectory, "Captures");
            TempDirectory = Path.Combine(DataDirectory, "temp");
        }
        else
        {
            DataDirectory = Path.Combine(appDataRoot, "Cometsnap");
            DefaultCapturesDirectory = Path.Combine(picturesRoot, "Cometsnap");
            TempDirectory = Path.Combine(tempRoot ?? Path.GetTempPath(), "Cometsnap");
        }
    }

    /// <summary>True when this exe was built as the portable download (see Cometsnap.App.csproj).</summary>
    public static bool PortableBuild { get; set; }

    public static AppPaths ForCurrentProcess()
    {
        var exe = Environment.ProcessPath;
        var exeDir = exe is null ? AppContext.BaseDirectory : Path.GetDirectoryName(exe)!;
        return new AppPaths(
            exeDir,
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            PortableBuild);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(ThumbnailCacheDirectory);
    }

    /// <summary>Empties the temporary folder (portable does this when it quits, so nothing piles up).</summary>
    public void ClearTemp()
    {
        try
        {
            if (Directory.Exists(TempDirectory)) Directory.Delete(TempDirectory, recursive: true);
        }
        catch
        {
            // A file still in use (a drag in progress): it goes next time.
        }
    }
}
