using System.Diagnostics;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.Native;

namespace Cometsnap.App.Services;

/// <summary>
/// Keeps Cometsnap's own memory in RAM while it waits in the tray. After a break Windows moves an
/// idle app's memory to disk, so the first screenshot key had to wait for the app to be read back:
/// too slow for Windows' keyboard hook deadline, and Snipping Tool got the key instead. This sets a
/// minimum amount of RAM Windows leaves the app (about what it already uses, capped), so nothing
/// new is used: Windows just stops taking it away. No upper limit is set.
/// </summary>
public static class StayResident
{
    private const long Floor = 48L << 20;  // 48 MB
    private const long Cap = 160L << 20;   // never ask for more than this
    private const long Margin = 8L << 20;

    private static long _pinned;

    /// <summary>Raises the minimum to what the app uses now (never lowers it). Cheap; call any time.</summary>
    public static void Pin()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var wanted = Math.Clamp(process.WorkingSet64 + Margin, Floor, Cap);
            if (wanted <= _pinned) return;
            if (Win32.KeepInRam(wanted, out var error))
            {
                var first = _pinned == 0;
                _pinned = wanted;
                if (first) Log.Info($"Keeping {wanted >> 20} MB in RAM so the screenshot key answers at once after a break");
            }
            else if (_pinned == 0)
            {
                Log.Error($"Could not keep Cometsnap in RAM (error {error})");
                _pinned = -1; // say it once; later calls try again quietly
            }
        }
        catch
        {
            // Only a speed-up.
        }
    }
}
