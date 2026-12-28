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

// From ShareX (https://github.com/ShareX/ShareX, commit f37106a), file ShareX.Platform.Windows/WindowsScreenCaptureService.cs.
// Changed for Cometsnap by Michael Solioz, December 2026: only the parts Cometsnap needs, using its own Win32
// declarations and types.

using System.ComponentModel;
using System.Runtime.InteropServices;
using Cometsnap.Core.Geometry;
using Cometsnap.Core.Native;

namespace Cometsnap.Core.ShareX;

/// <summary>GDI screen capture (BitBlt with CAPTUREBLT), ShareX's default capture method.</summary>
/// <remarks>Coordinates are physical pixels: the process is per monitor DPI aware, as the manifest declares.</remarks>
public static class ShareXScreenCapture
{
    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GdiFlush();

    /// <summary>BGRX pixels, top down, 4 bytes per pixel. Throws when Windows refuses, instead of returning a black image.</summary>
    public static byte[] Capture(PixelRect area)
    {
        IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
        IntPtr memoryDc = Win32.CreateCompatibleDC(screenDc);
        Win32.BITMAPINFOHEADER header = new Win32.BITMAPINFOHEADER
        {
            biSize = (uint)Marshal.SizeOf<Win32.BITMAPINFOHEADER>(),
            biWidth = area.Width,
            biHeight = -area.Height, // Top down
            biPlanes = 1,
            biBitCount = 32
        };

        IntPtr bitmap = Win32.CreateDIBSection(screenDc, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);

        if (bitmap == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            Win32.DeleteDC(memoryDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
            throw new Win32Exception(error, $"CreateDIBSection failed (Windows error {error}).");
        }

        IntPtr previous = Win32.SelectObject(memoryDc, bitmap);

        try
        {
            if (!Win32.BitBlt(memoryDc, 0, 0, area.Width, area.Height, screenDc, area.X, area.Y, Win32.SRCCOPY | Win32.CAPTUREBLT))
            {
                int error = Marshal.GetLastWin32Error();
                throw new Win32Exception(error, $"BitBlt failed (Windows error {error}).");
            }

            GdiFlush();
            byte[] pixels = GC.AllocateUninitializedArray<byte>(area.Width * 4 * area.Height);
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return pixels;
        }
        finally
        {
            Win32.SelectObject(memoryDc, previous);
            Win32.DeleteObject(bitmap);
            Win32.DeleteDC(memoryDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
