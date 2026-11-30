using System.Runtime.InteropServices;

namespace Cometsnap.Core.Text;

/// <summary>
/// Windows' built-in OCR engine (Windows.Media.Ocr), called directly through its WinRT interfaces.
/// Cometsnap uses only a handful of calls, so this small bridge replaces the 24 MB Windows SDK
/// projection (Microsoft.Windows.SDK.NET.dll) the app used to carry, which made every download bigger.
///
/// Every WinRT object is a COM pointer whose vtable starts with IUnknown (3 slots) and IInspectable
/// (3 slots); an interface's own methods start at slot 6, in the order of the Windows metadata
/// (Windows.Foundation.UniversalApiContract.winmd). Results come back as HRESULTs.
/// </summary>
public sealed class WindowsOcr : IDisposable
{
    // Interface ids from the Windows metadata.
    private static readonly Guid IID_IOcrEngineStatics = new("5bffa85a-3384-3540-9940-699120d428a8");
    private static readonly Guid IID_ISoftwareBitmapStatics = new("df0385db-672f-4a9d-806e-c2442f343e86");
    private static readonly Guid IID_ICryptographicBufferStatics = new("320b7e22-3cb0-4cdf-8663-1d28910065eb");
    private static readonly Guid IID_IAsyncInfo = new("00000036-0000-0000-c000-000000000046");

    private const int BitmapPixelFormatBgra8 = 87;
    private const int BitmapAlphaModePremultiplied = 0;
    private const int AsyncStarted = 0, AsyncCompleted = 1, AsyncCanceled = 2;

    private IntPtr _engine; // IOcrEngine

    private WindowsOcr(IntPtr engine, string? languageTag)
    {
        _engine = engine;
        LanguageTag = languageTag;
    }

    /// <summary>The language the engine reads, like "en-US".</summary>
    public string? LanguageTag { get; }

    /// <summary>The widest or tallest image the engine takes (OcrEngine.MaxImageDimension).</summary>
    public static unsafe int MaxImageDimension()
    {
        var statics = Factory("Windows.Media.Ocr.OcrEngine", IID_IOcrEngineStatics);
        try
        {
            uint max;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(statics, 6))(statics, &max));
            return (int)max;
        }
        finally { Marshal.Release(statics); }
    }

    /// <summary>
    /// An engine for the user's languages, else for the first language Windows can read.
    /// Null when Windows has no OCR language installed.
    /// </summary>
    public static unsafe WindowsOcr? TryCreate()
    {
        var statics = Factory("Windows.Media.Ocr.OcrEngine", IID_IOcrEngineStatics);
        try
        {
            IntPtr engine;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(statics, 10))(statics, &engine)); // TryCreateFromUserProfileLanguages
            if (engine == IntPtr.Zero)
            {
                IntPtr languages; // IVectorView<Language>
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(statics, 7))(statics, &languages)); // AvailableRecognizerLanguages
                try
                {
                    if (Size(languages) == 0) return null;
                    var first = At(languages, 0);
                    try { Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Slot(statics, 9))(statics, first, &engine)); } // TryCreateFromLanguage
                    finally { Marshal.Release(first); }
                }
                finally { Marshal.Release(languages); }
                if (engine == IntPtr.Zero) return null;
            }

            string? tag = null;
            IntPtr language; // ILanguage
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(engine, 7))(engine, &language) >= 0 && language != IntPtr.Zero) // RecognizerLanguage
            {
                try { tag = ReadString(language, 6); } // LanguageTag
                finally { Marshal.Release(language); }
            }
            return new WindowsOcr(engine, tag);
        }
        finally { Marshal.Release(statics); }
    }

    /// <summary>One line the engine found: its text and the box around its words, in image pixels.</summary>
    public readonly record struct Line(string Text, double Left, double Top, double Bottom);

    /// <summary>Reads the text in a premultiplied BGRA image (4 bytes a pixel, rows packed).</summary>
    public async Task<IReadOnlyList<Line>> RecognizeAsync(byte[] bgra, int width, int height)
    {
        ObjectDisposedException.ThrowIf(_engine == IntPtr.Zero, this);
        var bitmap = CreateBitmap(bgra, width, height);
        IntPtr operation; // IAsyncOperation<OcrResult>
        try
        {
            operation = StartRecognizing(_engine, bitmap);
        }
        finally { Marshal.Release(bitmap); }

        try
        {
            await WaitAsync(operation);
            return ReadResult(operation);
        }
        finally { Marshal.Release(operation); }
    }

    public void Dispose()
    {
        var engine = Interlocked.Exchange(ref _engine, IntPtr.Zero);
        if (engine != IntPtr.Zero) Marshal.Release(engine);
    }

    // ------------------------------------------------------------------ steps

    private static unsafe IntPtr CreateBitmap(byte[] bgra, int width, int height)
    {
        var crypto = Factory("Windows.Security.Cryptography.CryptographicBuffer", IID_ICryptographicBufferStatics);
        IntPtr buffer; // IBuffer
        try
        {
            fixed (byte* data = bgra)
                Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, byte*, IntPtr*, int>)Slot(crypto, 9))(crypto, (uint)bgra.Length, data, &buffer)); // CreateFromByteArray
        }
        finally { Marshal.Release(crypto); }

        var statics = Factory("Windows.Graphics.Imaging.SoftwareBitmap", IID_ISoftwareBitmapStatics);
        try
        {
            IntPtr bitmap; // SoftwareBitmap
            Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int, int, int, IntPtr*, int>)Slot(statics, 10))( // CreateCopyFromBuffer (with alpha mode)
                statics, buffer, BitmapPixelFormatBgra8, width, height, BitmapAlphaModePremultiplied, &bitmap));
            return bitmap;
        }
        finally
        {
            Marshal.Release(statics);
            Marshal.Release(buffer);
        }
    }

    private static unsafe IntPtr StartRecognizing(IntPtr engine, IntPtr bitmap)
    {
        IntPtr operation;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Slot(engine, 6))(engine, bitmap, &operation)); // RecognizeAsync
        return operation;
    }

    /// <summary>Waits for the operation by asking its IAsyncInfo, without a completion callback.</summary>
    private static async Task WaitAsync(IntPtr operation)
    {
        var info = QueryInterface(operation, IID_IAsyncInfo);
        try
        {
            var delay = 2;
            while (true)
            {
                var status = Status(info);
                if (status == AsyncCompleted) return;
                if (status == AsyncCanceled) throw new OperationCanceledException("Windows OCR was canceled");
                if (status != AsyncStarted)
                {
                    var error = ErrorCode(info);
                    Marshal.ThrowExceptionForHR(error < 0 ? error : unchecked((int)0x80004005));
                }
                await Task.Delay(delay).ConfigureAwait(false);
                delay = Math.Min(delay * 2, 20);
            }
        }
        finally { Marshal.Release(info); }
    }

    private static unsafe int ErrorCode(IntPtr info)
    {
        int error;
        ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(info, 8))(info, &error); // ErrorCode
        return error;
    }

    private static unsafe int Status(IntPtr info)
    {
        int status;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(info, 7))(info, &status)); // Status
        return status;
    }

    private static unsafe List<Line> ReadResult(IntPtr operation)
    {
        IntPtr result; // OcrResult
        Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(operation, 8))(operation, &result)); // GetResults
        var found = new List<Line>();
        if (result == IntPtr.Zero) return found;
        try
        {
            var lines = Get(result, 6); // Lines: IVectorView<OcrLine>
            try
            {
                var lineCount = Size(lines);
                for (uint i = 0; i < lineCount; i++)
                {
                    var line = At(lines, i);
                    try
                    {
                        var text = ReadString(line, 7); // Text
                        var words = Get(line, 6); // Words: IVectorView<OcrWord>
                        try
                        {
                            var wordCount = Size(words);
                            if (wordCount == 0) continue;
                            double left = double.MaxValue, top = double.MaxValue, bottom = 0;
                            for (uint w = 0; w < wordCount; w++)
                            {
                                var word = At(words, w);
                                try
                                {
                                    Rect r;
                                    Check(((delegate* unmanaged[Stdcall]<IntPtr, Rect*, int>)Slot(word, 6))(word, &r)); // BoundingRect
                                    left = Math.Min(left, r.X);
                                    top = Math.Min(top, r.Y);
                                    bottom = Math.Max(bottom, r.Y + r.Height);
                                }
                                finally { Marshal.Release(word); }
                            }
                            found.Add(new Line(text, left, top, bottom));
                        }
                        finally { Marshal.Release(words); }
                    }
                    finally { Marshal.Release(line); }
                }
            }
            finally { Marshal.Release(lines); }
        }
        finally { Marshal.Release(result); }
        return found;
    }

    // ------------------------------------------------------------------ WinRT plumbing

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public float X, Y, Width, Height;
    }

    private static unsafe void* Slot(IntPtr obj, int index) => (*(void***)obj)[index];

    private static void Check(int hr)
    {
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
    }

    /// <summary>A property getter that returns an object (slot <paramref name="slot"/>).</summary>
    private static unsafe IntPtr Get(IntPtr obj, int slot)
    {
        IntPtr value;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(obj, slot))(obj, &value));
        if (value == IntPtr.Zero) throw new InvalidOperationException("Windows OCR returned nothing");
        return value;
    }

    // IVectorView<T>: GetAt is slot 6, Size slot 7.
    private static unsafe IntPtr At(IntPtr vector, uint index)
    {
        IntPtr item;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(vector, 6))(vector, index, &item));
        return item;
    }

    private static unsafe uint Size(IntPtr vector)
    {
        uint size;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(vector, 7))(vector, &size));
        return size;
    }

    private static unsafe string ReadString(IntPtr obj, int slot)
    {
        IntPtr hstring;
        Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(obj, slot))(obj, &hstring));
        if (hstring == IntPtr.Zero) return "";
        try
        {
            uint length;
            var chars = WindowsGetStringRawBuffer(hstring, &length);
            return new string(chars, 0, (int)length);
        }
        finally { WindowsDeleteString(hstring); }
    }

    private static IntPtr QueryInterface(IntPtr obj, Guid iid)
    {
        Check(Marshal.QueryInterface(obj, in iid, out var result));
        return result;
    }

    private static IntPtr Factory(string className, Guid iid)
    {
        var hr = GetFactory(className, iid, out var factory);
        if (hr == CO_E_NOTINITIALIZED)
        {
            // A thread without COM: join the process' multithreaded apartment and ask again.
            RoInitialize(1);
            hr = GetFactory(className, iid, out factory);
        }
        Check(hr);
        return factory;
    }

    private const int CO_E_NOTINITIALIZED = unchecked((int)0x800401F0);

    private static unsafe int GetFactory(string className, Guid iid, out IntPtr factory)
    {
        IntPtr name;
        fixed (char* chars = className)
            Check(WindowsCreateString(chars, (uint)className.Length, &name));
        try
        {
            IntPtr result;
            var hr = RoGetActivationFactory(name, &iid, &result);
            factory = result;
            return hr;
        }
        finally { WindowsDeleteString(name); }
    }

    [DllImport("combase.dll")]
    private static extern unsafe int RoGetActivationFactory(IntPtr activatableClassId, Guid* iid, IntPtr* factory);

    [DllImport("combase.dll")]
    private static extern int RoInitialize(int initType);

    [DllImport("combase.dll")]
    private static extern unsafe int WindowsCreateString(char* sourceString, uint length, IntPtr* hstring);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("combase.dll")]
    private static extern unsafe char* WindowsGetStringRawBuffer(IntPtr hstring, uint* length);
}
