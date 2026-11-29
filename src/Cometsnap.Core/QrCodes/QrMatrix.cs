namespace Cometsnap.Core.QrCodes;

/// <summary>
/// The squares of a QR code: <see cref="Size"/> x <see cref="Size"/>, true = dark. Plain data, so
/// the drawing code stays the same whatever made the code (ZXing here, Core Image on the Mac).
/// </summary>
public sealed class QrMatrix
{
    public int Size { get; }
    private readonly bool[] _dark;

    public QrMatrix(int size, bool[] dark)
    {
        if (size < 21 || dark.Length != size * size) throw new ArgumentException("Not a QR code matrix");
        Size = size;
        _dark = dark;
    }

    /// <summary>Dark square? Outside the code is light.</summary>
    public bool this[int x, int y] => x >= 0 && y >= 0 && x < Size && y < Size && _dark[y * Size + x];

    /// <summary>Which corner eye (0 top left, 1 top right, 2 bottom left) a square belongs to, or -1.</summary>
    public int EyeAt(int x, int y)
    {
        if (y < 7 && x < 7) return 0;
        if (y < 7 && x >= Size - 7) return 1;
        if (x < 7 && y >= Size - 7) return 2;
        return -1;
    }

    /// <summary>Top-left square of each corner eye.</summary>
    public (int X, int Y) EyeOrigin(int eye) => eye switch
    {
        1 => (Size - 7, 0),
        2 => (0, Size - 7),
        _ => (0, 0),
    };
}
