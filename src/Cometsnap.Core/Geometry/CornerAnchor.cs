namespace Cometsnap.Core.Geometry;

/// <summary>
/// Where a corner card (the Copied card, the color toast) goes: bottom-right of a work area,
/// computed from the card's real, measured size. Whatever the card holds (new buttons, longer
/// text, another language), it never leaves the work area: when it is too wide it is pinned to
/// the left edge, and <see cref="MaxExtent"/> tells the card how big it may get at all.
/// Everything is in one unit (physical pixels on Windows and Linux).
/// </summary>
public static class CornerAnchor
{
    /// <summary>Top-left position for a card of <paramref name="width"/> × <paramref name="height"/>.</summary>
    public static (int X, int Y) BottomRight(int workLeft, int workTop, int workRight, int workBottom, int width, int height, int margin)
    {
        var x = workRight - width - margin;
        var y = workBottom - height - margin;
        return (Math.Max(workLeft, x), Math.Max(workTop, y));
    }

    /// <summary>The largest size a card may take along one side of the work area, margins included.</summary>
    public static int MaxExtent(int workSize, int margin) => Math.Max(0, workSize - 2 * margin);
}
