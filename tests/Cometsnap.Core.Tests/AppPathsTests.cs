using Cometsnap.Core.Settings;
using Cometsnap.Core.Storage;

namespace Cometsnap.Core.Tests;

public class AppPathsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cometsnap-test").FullName;

    [Fact]
    public void Normal_mode_uses_user_folders()
    {
        var p = new AppPaths(_dir, @"C:\AppData", @"C:\Pictures");
        Assert.False(p.IsPortable);
        Assert.Equal(Path.Combine(@"C:\AppData", "Cometsnap"), p.DataDirectory);
        Assert.Equal(Path.Combine(@"C:\Pictures", "Cometsnap"), p.DefaultCapturesDirectory);
    }

    [Fact]
    public void Portable_marker_keeps_everything_beside_the_exe()
    {
        File.WriteAllText(Path.Combine(_dir, AppPaths.PortableMarker), "");
        var p = new AppPaths(_dir, @"C:\AppData", @"C:\Pictures");
        Assert.True(p.IsPortable);
        Assert.StartsWith(_dir, p.DataDirectory);
        Assert.StartsWith(_dir, p.DefaultCapturesDirectory);
    }

    [Fact]
    public void Portable_build_keeps_everything_in_one_folder_beside_the_exe()
    {
        var p = new AppPaths(_dir, @"C:\AppData", @"C:\Pictures", portableBuild: true);
        Assert.True(p.IsPortable);
        var data = Path.Combine(_dir, AppPaths.PortableFolderName);
        Assert.Equal(data, p.DataDirectory);
        Assert.StartsWith(data, p.DefaultCapturesDirectory);
        Assert.StartsWith(data, p.SettingsFile);
        Assert.StartsWith(data, p.LogFile);
        Assert.StartsWith(data, p.ThumbnailCacheDirectory);
        Assert.StartsWith(data, p.TempDirectory);
        // It can still read the installed app's settings to take them along.
        Assert.Equal(Path.Combine(@"C:\AppData", "Cometsnap", "settings.json"), p.UserSettingsFile);
    }

    [Fact]
    public void Portable_keeps_an_older_captures_folder_beside_the_exe()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "Captures"));
        var p = new AppPaths(_dir, @"C:\AppData", @"C:\Pictures", portableBuild: true);
        Assert.Equal(Path.Combine(_dir, "Captures"), p.DefaultCapturesDirectory);
    }

    [Fact]
    public void Clearing_temp_removes_only_the_temp_folder()
    {
        var p = new AppPaths(_dir, @"C:\AppData", @"C:\Pictures", portableBuild: true);
        p.EnsureCreated();
        Directory.CreateDirectory(p.TempDirectory);
        File.WriteAllText(Path.Combine(p.TempDirectory, "qr.png"), "x");
        File.WriteAllText(p.SettingsFile, "{}");
        p.ClearTemp();
        Assert.False(Directory.Exists(p.TempDirectory));
        Assert.True(File.Exists(p.SettingsFile));
    }

    [Fact]
    public void Portable_update_swaps_the_exe_and_cleans_up()
    {
        var exe = Path.Combine(_dir, "Cometsnap-x64.exe");
        File.WriteAllText(exe, "old");
        var download = Cometsnap.Core.Updates.PortableUpdate.DownloadPathFor(exe);
        File.WriteAllText(download, "new");
        Assert.True(Cometsnap.Core.Updates.PortableUpdate.CanWriteBeside(exe));
        Assert.True(Cometsnap.Core.Updates.PortableUpdate.Swap(exe, download));
        Assert.Equal("new", File.ReadAllText(exe));
        Assert.Equal("old", File.ReadAllText(Cometsnap.Core.Updates.PortableUpdate.OldPathFor(exe)));
        Assert.True(Cometsnap.Core.Updates.PortableUpdate.CleanUp(exe));
        Assert.False(File.Exists(Cometsnap.Core.Updates.PortableUpdate.OldPathFor(exe)));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Portable_update_puts_everything_back_when_the_new_file_is_missing()
    {
        var exe = Path.Combine(_dir, "Cometsnap-x64.exe");
        File.WriteAllText(exe, "old");
        Assert.False(Cometsnap.Core.Updates.PortableUpdate.Swap(exe, Path.Combine(_dir, "nope.update")));
        Assert.Equal("old", File.ReadAllText(exe));
    }

    [Fact]
    public void Settings_round_trip_and_survive_corruption()
    {
        var file = Path.Combine(_dir, "settings.json");
        var s = new AppSettings { LoupeCorner = LoupeCorner.TopRight, CaptureHotkey = "Ctrl+Shift+X" };
        s.Save(file);
        var loaded = AppSettings.Load(file);
        Assert.Equal(LoupeCorner.TopRight, loaded.LoupeCorner);
        Assert.Equal("Ctrl+Shift+X", loaded.CaptureHotkey);

        File.WriteAllText(file, "{ this is not json");
        Assert.Equal(LoupeCorner.BottomLeft, AppSettings.Load(file).LoupeCorner);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }
}
