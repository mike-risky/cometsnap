using System.IO;

namespace Cometsnap.Core.Updates;

/// <summary>
/// Updates portable Cometsnap in place: the new exe is downloaded next to the running one, the
/// running file steps aside as "Cometsnap-x64.exe.old" (Windows lets a running exe be renamed, not
/// deleted), the new file takes its name and starts. The next start removes the .old file.
/// </summary>
public static class PortableUpdate
{
    public static string DownloadPathFor(string exe) => exe + ".update";
    public static string OldPathFor(string exe) => exe + ".old";

    /// <summary>Whether new files can go beside the exe (false on a read-only stick or in Program Files).</summary>
    public static bool CanWriteBeside(string exe)
    {
        try
        {
            var dir = Path.GetDirectoryName(exe);
            if (string.IsNullOrEmpty(dir)) return false;
            var probe = Path.Combine(dir, $".cometsnap-write-test-{Environment.ProcessId}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Puts <paramref name="downloaded"/> in place of <paramref name="exe"/>. On failure everything
    /// is put back as it was and false is returned.
    /// </summary>
    public static bool Swap(string exe, string downloaded)
    {
        var old = OldPathFor(exe);
        try
        {
            if (File.Exists(old)) File.Delete(old);
        }
        catch
        {
            return false; // an older update's leftover is still running
        }

        try
        {
            File.Move(exe, old);
        }
        catch
        {
            return false;
        }

        try
        {
            File.Move(downloaded, exe);
            return true;
        }
        catch
        {
            try { File.Move(old, exe); } catch { /* leaves the .old file: the user can rename it back */ }
            return false;
        }
    }

    /// <summary>Removes what an update left behind. True when nothing is left (or there was nothing).</summary>
    public static bool CleanUp(string exe)
    {
        var done = true;
        foreach (var leftover in new[] { OldPathFor(exe), DownloadPathFor(exe), DownloadPathFor(exe) + ".part" })
        {
            try
            {
                if (File.Exists(leftover)) File.Delete(leftover);
            }
            catch
            {
                done = false; // the previous Cometsnap is still closing
            }
        }
        return done;
    }
}
