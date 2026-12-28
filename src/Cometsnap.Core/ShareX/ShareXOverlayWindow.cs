#region License Information (GPL v3)

/*
    ShareX - A program that allows you to take screenshots and share any file type
    Copyright (c) 2007-2026 ShareX Team

    This program is free software; you can redistribute it and/or
    modify it under the terms of the GNU General Public License
    as published by the Free Software Foundation; either version 2
    of the License, or (at your option) any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with this program; if not, write to the Free Software
    Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.

    Optionally you can also view the license at <http://www.gnu.org/licenses/>.
*/

#endregion License Information (GPL v3)

// From ShareX (https://github.com/ShareX/ShareX, commit f37106a), file ShareX.Platform.Windows/WindowsWindowService.cs.
// Changed for Cometsnap by Michael Solioz, December 2026: only the parts Cometsnap needs, using its own Win32
// declarations and types.

using System.Runtime.InteropServices;
using Cometsnap.Core.Geometry;
using Cometsnap.Core.Native;

namespace Cometsnap.Core.ShareX;

/// <summary>Keeps a region capture overlay at one DPI scale and exactly over the whole desktop.</summary>
public static unsafe class ShareXOverlayWindow
{
    private const nuint FixedScaleSubclassId = 0x53585343; // "SXSC"
    private const uint WM_NCDESTROY = 0x0082;

    /// <summary>
    /// Drops WM_DPICHANGED before the UI framework sees it, so the window keeps its scale and its size in device pixels.
    /// Windows does not resize a window that leaves WM_DPICHANGED unhandled.
    /// </summary>
    public static bool KeepScaleFixed(IntPtr window) =>
        window != IntPtr.Zero && SetWindowSubclass(window, &FixedScaleWindowProcedure, FixedScaleSubclassId, 0);

    [UnmanagedCallersOnly]
    private static nint FixedScaleWindowProcedure(IntPtr hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == Win32.WM_DPICHANGED)
        {
            return 0;
        }

        if (message == WM_NCDESTROY)
        {
            RemoveWindowSubclass(hwnd, &FixedScaleWindowProcedure, id);
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    /// <summary>Puts the window back when Windows moved or resized it. True when it had to.</summary>
    public static bool EnsureWindowPosition(IntPtr window, PixelRect bounds)
    {
        if (window == IntPtr.Zero || !Win32.GetWindowRect(window, out RECT rect) ||
            (rect.Left == bounds.X && rect.Top == bounds.Y && rect.Width == bounds.Width && rect.Height == bounds.Height))
        {
            return false;
        }

        // Move in screen coordinates without reordering or activating.
        Win32.SetWindowPos(window, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
            Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        return true;
    }

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hwnd,
        delegate* unmanaged<IntPtr, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hwnd,
        delegate* unmanaged<IntPtr, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(IntPtr hwnd, uint message, nuint wParam, nint lParam);
}
