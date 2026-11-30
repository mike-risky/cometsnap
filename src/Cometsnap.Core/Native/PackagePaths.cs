using System.Runtime.InteropServices;
using System.Text;

namespace Cometsnap.Core.Native;

/// <summary>
/// Finds where an installed Store app (an MSIX package, like Snipping Tool) lives, with plain Win32
/// calls (kernel32, Windows 8+), so no WinRT projection is needed.
/// </summary>
public static unsafe class PackagePaths
{
    /// <summary>
    /// Install folders of a package family's packages for this user, newest version first.
    /// Empty when the app is not installed. Example family: "Microsoft.ScreenSketch_8wekyb3d8bbwe".
    /// </summary>
    public static IReadOnlyList<(Version Version, string Path)> ForFamily(string familyName)
    {
        var found = new List<(Version, string)>();
        try
        {
            uint count = 0, bufferLength = 0;
            var hr = GetPackagesByPackageFamily(familyName, ref count, null, ref bufferLength, null);
            if (count == 0 || (hr != 0 && hr != ErrorInsufficientBuffer)) return found;

            var names = new IntPtr[count];
            var buffer = new char[bufferLength];
            unsafe
            {
                fixed (char* chars = buffer)
                {
                    hr = GetPackagesByPackageFamily(familyName, ref count, names, ref bufferLength, chars);
                    if (hr != 0) return found;
                    for (var i = 0; i < count; i++)
                    {
                        var fullName = new string((char*)names[i]);
                        if (PathOf(fullName) is { } path) found.Add((VersionOf(fullName), path));
                    }
                }
            }
        }
        catch (Exception)
        {
            // Windows 7 (no packages) or a call that failed: nothing found.
        }
        found.Sort((a, b) => b.Item1.CompareTo(a.Item1));
        return found;
    }

    /// <summary>"Name_1.2.3.4_x64__publisher" → 1.2.3.4.</summary>
    public static Version VersionOf(string packageFullName)
    {
        var parts = packageFullName.Split('_');
        return parts.Length > 1 && Version.TryParse(parts[1], out var v) ? v : new Version(0, 0);
    }

    private static string? PathOf(string fullName)
    {
        uint length = 0;
        var hr = GetPackagePathByFullName(fullName, ref length, null);
        if (hr != ErrorInsufficientBuffer || length == 0) return null;
        var path = new StringBuilder((int)length);
        return GetPackagePathByFullName(fullName, ref length, path) == 0 ? path.ToString() : null;
    }

    private const int ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern unsafe int GetPackagesByPackageFamily(string packageFamilyName, ref uint count, IntPtr[]? packageFullNames, ref uint bufferLength, char* buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackagePathByFullName(string packageFullName, ref uint pathLength, StringBuilder? path);
}
