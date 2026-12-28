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

// From ShareX (https://github.com/ShareX/ShareX, commit f37106a), file ShareX.Platform.Windows/WindowsClipboardService.cs.
// Changed for Cometsnap by Michael Solioz, December 2026: only the parts Cometsnap needs, using its own Win32
// declarations and types.

using System.Runtime.InteropServices;
using Cometsnap.Core.Native;

namespace Cometsnap.Core.ShareX;

/// <summary>
/// Win32 clipboard. Images are published as PNG (keeps transparency) and as a DIB for older applications.
/// Needs no STA thread, so a capture can be copied in the background while the app stays responsive.
/// </summary>
public static unsafe class ShareXClipboard
{
    private const uint CF_DIB = 8;
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;
    private static readonly IntPtr HWND_MESSAGE = new(-3);
    private static readonly uint PngFormat = RegisterClipboardFormat("PNG");

    public static bool SetText(string text)
    {
        byte[] bytes = new byte[(text.Length + 1) * 2];
        MemoryMarshal.AsBytes(text.AsSpan()).CopyTo(bytes);
        return Write(() => SetData(CF_UNICODETEXT, bytes));
    }

    // A bottom-up CF_DIB of our own lets Windows synthesize CF_BITMAP and CF_DIBV5.
    public static bool SetImage(byte[]? png, byte[] dib) =>
        Write(() => SetData(CF_DIB, dib) & (png == null || SetData(PngFormat, png)));

    /// <summary>Converts to a bottom up 32 bit BI_RGB DIB, the most widely understood clipboard bitmap.</summary>
    public static byte[] CreateDib(byte[] pixels, int width, int height, int stride)
    {
        int headerSize = sizeof(Win32.BITMAPINFOHEADER);
        byte[] dib = new byte[headerSize + stride * height];

        fixed (byte* pointer = dib)
        {
            *(Win32.BITMAPINFOHEADER*)pointer = new Win32.BITMAPINFOHEADER
            {
                biSize = (uint)headerSize,
                biWidth = width,
                biHeight = height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0, // BI_RGB
                biSizeImage = (uint)(stride * height)
            };
        }

        for (int y = 0; y < height; y++)
        {
            Buffer.BlockCopy(pixels, y * stride, dib, headerSize + (height - 1 - y) * stride, stride);
        }

        return dib;
    }

    private static bool SetData(uint format, byte[] data)
    {
        IntPtr memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)data.Length);

        if (memory == IntPtr.Zero)
        {
            return false;
        }

        IntPtr pointer = GlobalLock(memory);

        if (pointer == IntPtr.Zero)
        {
            GlobalFree(memory);
            return false;
        }

        Marshal.Copy(data, 0, pointer, data.Length);
        GlobalUnlock(memory);

        if (SetClipboardData(format, memory) == IntPtr.Zero)
        {
            // Ownership only passes to the system on success.
            GlobalFree(memory);
            return false;
        }

        return true;
    }

    private static bool Write(Func<bool> write)
    {
        // SetClipboardData fails when the clipboard was opened without an owner window, so use a message only window.
        IntPtr owner = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        try
        {
            if (!Open(owner))
            {
                return false;
            }

            try
            {
                EmptyClipboard();
                return write();
            }
            finally
            {
                CloseClipboard();
            }
        }
        finally
        {
            if (owner != IntPtr.Zero)
            {
                DestroyWindow(owner);
            }
        }
    }

    /// <summary>The clipboard is a shared resource; another app may hold it. Gives up after a second.</summary>
    private static bool Open(IntPtr owner)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (OpenClipboard(owner))
            {
                return true;
            }

            Thread.Sleep(50);
        }

        return false;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClipboardFormatW")]
    private static extern uint RegisterClipboardFormat(string name);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(IntPtr owner);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint format, IntPtr memory);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr memory);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr memory);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr memory);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string? windowName, uint style, int x, int y,
        int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);
}
