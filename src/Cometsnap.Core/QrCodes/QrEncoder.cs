using ZXing;
using ZXing.QrCode.Internal;

namespace Cometsnap.Core.QrCodes;

/// <summary>Turns text into the squares of a QR code with ZXing (offline). Windows and Linux; the Mac uses Core Image.</summary>
public static class QrEncoder
{
    /// <summary>The biggest text a code holds here (version 40, low correction, bytes) is about 2,900 bytes.</summary>
    public const int MaxBytes = 2900;

    /// <summary>The code for <paramref name="text"/>, or null when it is empty or too long for a QR code.</summary>
    public static QrMatrix? Encode(string text, char errorCorrection)
    {
        if (string.IsNullOrEmpty(text) || System.Text.Encoding.UTF8.GetByteCount(text) > MaxBytes) return null;
        var level = errorCorrection switch
        {
            'L' => ErrorCorrectionLevel.L,
            'Q' => ErrorCorrectionLevel.Q,
            'H' => ErrorCorrectionLevel.H,
            _ => ErrorCorrectionLevel.M,
        };
        var hints = new Dictionary<EncodeHintType, object>();
        // Plain ASCII stays plain (smaller codes, read by every scanner); anything else is UTF-8.
        if (text.Any(c => c > 127)) hints[EncodeHintType.CHARACTER_SET] = "UTF-8";
        try
        {
            var code = Encoder.encode(text, level, hints);
            var m = code.Matrix;
            var size = m.Width;
            var dark = new bool[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    dark[y * size + x] = m[x, y] == 1;
            return new QrMatrix(size, dark);
        }
        catch (WriterException)
        {
            return null; // too long for this correction level
        }
    }
}
